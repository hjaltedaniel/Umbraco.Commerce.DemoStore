using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco.Mapping;
using Umbraco.Commerce.Cms.Models;
using Umbraco.Commerce.Core.Services;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;
using ProductVariant = Umbraco.Commerce.DemoStore.Models.ProductVariant;

namespace Umbraco.Commerce.DemoStore;

internal sealed class CommercePriceConverter(ICurrencyService currencyService) : IPropertyMappingConverter<MultiCurrency?>
{
    public async ValueTask<MultiCurrency?> ConvertAsync(PropertyMappingContext context, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var source = context.Property.GetValue() as PricePropertyValue;
        var prices = source?.ToDictionary(price => price.CurrencyId, price => price.Value) ?? [];
        if (context.PublishedContent is ProductPage product)
        {
            var variants = product.Children<ProductVariant>().ToArray();
            if (variants.Length > 0)
            {
                prices = variants.SelectMany(variant => EffectivePrices(prices, variant.Price))
                    .GroupBy(price => price.Key)
                    .ToDictionary(group => group.Key, group => group.Min(price => price.Value));
            }
        }

        if (prices.Count == 0)
        {
            return null;
        }

        var currencies = await currencyService.GetCurrenciesAsync(prices.Keys.ToArray());
        return new MultiCurrency(currencies.Select(currency => new Money(currency.Code, prices[currency.Id])).ToList());
    }

    internal static Dictionary<Guid, decimal> EffectivePrices(Dictionary<Guid, decimal> parent, PricePropertyValue? variant)
    {
        var prices = new Dictionary<Guid, decimal>(parent);
        if (variant != null)
        {
            foreach (var price in variant)
                prices[price.CurrencyId] = price.Value;
        }

        return prices;
    }
}
