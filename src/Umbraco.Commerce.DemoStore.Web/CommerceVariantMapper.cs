using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco.Mapping;
using Umbraco.Commerce.Core.Services;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;
using RelewiseVariant = Relewise.Client.DataTypes.ProductVariant;

namespace Umbraco.Commerce.DemoStore;

internal sealed class CommerceVariantMapper(
    CollectionBrandMapper brandMapper,
    ICurrencyService currencyService,
    CommerceVariantUpdates updates) : IEntityMapper<Product>
{
    public async Task MapAsync(EntityMappingContext<Product> context, CancellationToken cancellationToken)
    {
        await brandMapper.MapAsync(context, cancellationToken);
        var page = (MultiVariantProductPage)context.PublishedContent;
        var parentPrices = page.Price?.ToDictionary(price => price.CurrencyId, price => price.Value) ?? [];
        var variants = page.Variants?
            .Select(item => (Item: item, Content: (ProductMultiVariant)item.Content))
            .Select(variant => (variant.Item, variant.Content,
                Prices: CommercePriceConverter.EffectivePrices(parentPrices, variant.Content.Price)))
            .ToArray() ?? [];

        var listingPrices = variants.Length == 0
            ? parentPrices
            : variants.SelectMany(variant => variant.Prices)
                .GroupBy(price => price.Key)
                .ToDictionary(group => group.Key, group => group.Min(price => price.Value));
        var currencies = listingPrices.Count == 0
            ? []
            : (await currencyService.GetCurrenciesAsync(listingPrices.Keys.ToArray())).ToArray();

        MultiCurrency? MapPrices(Dictionary<Guid, decimal> prices)
        {
            var amounts = currencies.Where(currency => prices.ContainsKey(currency.Id))
                .Select(currency => new Money(currency.Code, prices[currency.Id]))
                .ToList();
            return amounts.Count == 0 ? null : new MultiCurrency(amounts);
        }

        context.Entity.SalesPrice = MapPrices(listingPrices);
        var mappedVariants = new List<RelewiseVariant>(variants.Length);
        foreach (var (item, content, prices) in variants)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var variant = new RelewiseVariant(content.Key.ToString("D"))
            {
                SalesPrice = MapPrices(prices),
                Data = new Dictionary<string, DataValue?>
                {
                    ["sku"] = new DataValue(content.Sku)
                }
            };
            foreach (var (attribute, value) in item.Config.Attributes)
            {
                variant.Data[attribute] = new DataValue(value);
            }

            if (content.Image is { } image)
            {
                variant.Data["image"] = new DataValue(image.Content.Url());
            }

            mappedVariants.Add(variant);
        }

        updates.SetVariants(context.Entity, mappedVariants);
    }
}
