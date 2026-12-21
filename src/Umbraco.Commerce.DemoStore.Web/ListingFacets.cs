using System.Globalization;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;
using static Umbraco.Commerce.DemoStore.ProductListingViewComponent;

namespace Umbraco.Commerce.DemoStore;

internal sealed record PriceBand(string Key, string Label, decimal? Min, decimal? Max)
{
    internal static readonly PriceBand[] Defaults = FromBreaks("10,20,50");

    internal static PriceBand[] FromBreaks(string input)
    {
        var bands = new List<PriceBand>();
        decimal lower = 0;
        foreach (var token in input.Split(',', StringSplitOptions.TrimEntries))
        {
            if (!decimal.TryParse(token, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var upper)
                || upper <= lower || upper > int.MaxValue || decimal.Round(upper, 2) != upper)
                return [];

            var end = upper.ToString("0.##", CultureInfo.InvariantCulture);
            bands.Add(lower == 0
                ? new($"under-{end}", $"Under {{0}}{end}", null, upper)
                : new(FormattableString.Invariant($"{lower:0.##}-{end}"),
                    FormattableString.Invariant($"{{0}}{lower:0.##}–{{0}}{upper - 0.01m:0.00}"), lower, upper));
            lower = upper;
        }
        var last = lower.ToString("0.##", CultureInfo.InvariantCulture);
        bands.Add(new($"{last}-plus", $"{{0}}{last} and over", lower, null));
        return bands.ToArray();
    }
}

internal sealed record FacetSetting(string Field, int Limit = 0, PriceBand[]? Bands = null, int SliderMaximum = 0)
{
    internal static FacetSetting[] Resolve(IPublishedContent page, bool useRelewise, bool hasCurrency)
    {
        if (!useRelewise) return [];
        var blocks = page is SearchPage ? null : page.Value<BlockListModel>("listingFacets");
        if (page is not SearchPage && blocks is not { Count: > 0 })
            blocks = page.GetHomePage().Value<BlockListModel>("listingFacets");

        FacetSetting[] settings = blocks is { Count: > 0 }
            ? blocks.Select(block => Read(block.Content)).OfType<FacetSetting>().DistinctBy(x => x.Field).ToArray()
            : [new(TastingNotesField), new(PriceField, Bands: PriceBand.Defaults), new(BrandField), new(CategoryField)];
        return settings.Where(setting => setting.Field switch
        {
            BrandField => page is not CollectionPage,
            CategoryField => page is not CategoryPage,
            PriceField => hasCurrency,
            _ => true
        }).ToArray();
    }

    private static FacetSetting? Read(IPublishedElement block)
    {
        var limit = block.Value<int>("visibleValues");
        if (block.ContentType.Alias == "listingPriceRanges")
        {
            var input = block.Value<string>("priceBreaks");
            var bands = string.IsNullOrWhiteSpace(input) ? PriceBand.Defaults : PriceBand.FromBreaks(input);
            return new(PriceField, limit, bands.Length > 0 ? bands : PriceBand.Defaults);
        }

        return block.ContentType.Alias switch
        {
            "listingBrand" => new(BrandField, limit),
            "listingCategory" => new(CategoryField, limit),
            "listingTastingNotes" => new(TastingNotesField, limit),
            "listingPriceSlider" => new(PriceField, SliderMaximum: block.Value<int>("sliderMaximum") is > 0 and var max ? max : 100),
            _ => null
        };
    }
}
