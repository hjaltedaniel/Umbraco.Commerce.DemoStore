using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Relewise.Integrations.Umbraco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Search;
using Umbraco.Cms.Core.Search.Querying;
using Umbraco.Cms.Core.Search.Querying.Faceting;
using Umbraco.Cms.Core.Search.Querying.Filtering;
using Umbraco.Cms.Core.Search.Querying.Sorting;
using Umbraco.Cms.Core.Services;
using Umbraco.Commerce.Core.Models;
using Umbraco.Commerce.Core.Services;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Commerce.Extensions;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore;

public sealed record ListingOption(string Value, string Label, long Count, bool Selected);
public sealed record ListingFacet(string Name, string Label, IReadOnlyList<ListingOption> Options,
    int Limit = 0, int SliderMaximum = 0, string CurrencySymbol = "");
public sealed record ProductListing(
    ProductListingRequest Query, bool IsSearch, bool CanSortByPrice, long Total,
    IReadOnlyList<IProductPage> Products, IReadOnlyList<ListingFacet> Facets, bool Failed = false)
{
    public long TotalPages => (Total + Query.PageSize - 1) / Query.PageSize;
    public bool HasFilters => Query.HasPriceRange || Facets.Any(facet => facet.Options.Any(option => option.Selected));
}

public sealed class ProductListingViewComponent(
    ISearcherResolver searchers,
    IPublishedContentCache contentCache,
    IContentTypeService contentTypes,
    ICurrencyService currencies,
    IMemoryCache cache,
    IServiceProvider services,
    ILogger<ProductListingViewComponent> logger) : ViewComponent
{
    internal const string IdField = "productId";
    internal const string BrandField = "brand";
    internal const string CategoryField = "category";
    internal const string TastingNotesField = "tastingNotes";
    internal const string NameField = "productName";
    internal const string PriceField = "price";

    public async Task<IViewComponentResult> InvokeAsync(IPublishedContent currentPage)
    {
        var isSearch = currentPage is SearchPage;
        var configuration = services.GetService<RelewiseUmbracoConfiguration>();
        var listingSearcher = configuration is null ? null : searchers.GetSearcher(ProductListingRequest.Provider);
        var useRelewise = listingSearcher != null;
        var currencyId = useRelewise && currentPage.GetStore() is { } store
            ? (await currentPage.GetCurrentOrderAsync())?.CurrencyId ?? store.BaseCurrencyId
            : null;
        var currency = currencyId is { } id
            ? await currencies.GetCurrencyAsync(id)
            : null;
        var settings = FacetSetting.Resolve(currentPage, useRelewise, currency != null);
        var query = ProductListingRequest.Read(Request, isSearch, settings, currency != null);

        if (isSearch && query.Term.Length == 0)
        {
            return View("Default", new ProductListing(query, true, false, 0, [], []));
        }

        query = query with
        {
            ShopAll = currentPage is ProductsPage,
            Brands = await KeepPublishedKeysAsync(query.Brands, CollectionPage.ModelTypeAlias),
            Categories = await KeepPublishedKeysAsync(query.Categories, CategoryPage.ModelTypeAlias)
        };

        var filters = new List<Filter>();
        var facets = new List<Facet>();
        if (configuration != null && useRelewise)
        {
            if (currentPage is CollectionPage)
                filters.Add(new KeywordFilter(BrandField, [configuration.GetContentId(currentPage)], false));
            if (currentPage is CategoryPage)
                filters.Add(new KeywordFilter(CategoryField, [configuration.GetContentId(currentPage)], false));
            if (currency != null)
                HttpContext.Features.Set(new ListingCurrency(currency.Code));

            foreach (var setting in settings)
            {
                if (setting.Field != PriceField)
                {
                    var values = setting.Field switch
                    {
                        BrandField => query.Brands,
                        CategoryField => query.Categories,
                        _ => query.TastingNotes
                    };
                    AddKeywordFacet(setting.Field, values, facets, filters);
                }
                else if (setting.Bands is { } bands)
                {
                    facets.Add(new DecimalRangeFacet(PriceField, bands
                        .Select(band => new DecimalRangeFacetRange(band.Key, band.Min, band.Max)).ToArray()));
                    if (query.Prices.Length > 0)
                        filters.Add(new DecimalRangeFilter(PriceField, bands
                            .Where(band => query.Prices.Contains(band.Key))
                            .Select(band => new DecimalRangeFilterRange(band.Min, band.Max)).ToArray(), false));
                }
                else
                {
                    // Relewise uses an exclusive upper bound. Include the slider's displayed amount.
                    decimal? upper = query.MaxPrice + 0.01m;
                    facets.Add(new DecimalRangeFacet(PriceField, [new DecimalRangeFacetRange("slider", query.MinPrice ?? 0, upper)]));
                    if (query.HasPriceRange)
                        filters.Add(new DecimalRangeFilter(PriceField, [new DecimalRangeFilterRange(query.MinPrice ?? 0, upper)], false));
                }
            }
        }
        else
        {
            var typeKeys = new[] { ProductPage.ModelTypeAlias, MultiVariantProductPage.ModelTypeAlias }
                .Select(alias => contentTypes.Get(alias)?.Key.ToString("D")).OfType<string>().ToArray();
            filters.Add(new KeywordFilter(Constants.Search.FieldNames.ContentTypeId, typeKeys, false));
            if (currentPage is CollectionPage)
                filters.Add(new KeywordFilter(Constants.Search.FieldNames.PathIds, [currentPage.Key.ToString("D")], false));
            if (currentPage is CategoryPage)
                filters.Add(new KeywordFilter("categories", [currentPage.Key.ToString("D")], false));
        }

        var index = useRelewise ? ProductListingRequest.Provider : Constants.Search.IndexAliases.PublishedContent;
        var searcher = listingSearcher ?? searchers.GetSearcher(index);
        var sorters = GetSorters(query.Sort, useRelewise, isSearch);
        SearchResult result;
        var groups = new List<ListingFacet>();
        var skip = (query.Page - 1) * query.PageSize;
        try
        {
            if (searcher == null)
                throw new InvalidOperationException("The product listing search provider is unavailable.");

            Task<SearchResult> Search(int offset, int take) =>
                searcher.SearchAsync(index, query: isSearch ? query.Term : null, filters: filters, facets: facets,
                    sorters: sorters, culture: CultureInfo.CurrentUICulture.Name, skip: offset,
                    take: take, cancellationToken: HttpContext.RequestAborted);

            if (!isSearch)
                result = await Search(skip, query.PageSize);
            else
            {
                // Pack formats live on Umbraco variants. Count across all hits before paging.
                const int batchSize = 1000;
                result = await Search(0, batchSize);
                var hits = result.Documents.ToList();
                while (hits.Count < result.Total)
                {
                    var batch = await Search(hits.Count, batchSize);
                    if (!batch.Documents.Any()) break;
                    hits.AddRange(batch.Documents);
                }

                var root = currentPage.Root();
                var formats = cache.GetOrCreate(("pack-formats", root.Key, CultureInfo.CurrentUICulture.Name), entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
                    return root.Descendants<ProductPage>().ToDictionary(product => product.Key, ProductFormats);
                })!;
                bool Matches(Guid id, string format) => formats.TryGetValue(id, out var packs) && packs.Contains(format);
                ListingOption Option(string value, string label) =>
                    new(value, label, hits.Count(hit => Matches(hit.Id, value)), query.Formats.Contains(value));
                groups.Add(new ListingFacet("format", "Format", [Option("bags", "Tea bags"), Option("loose-leaf", "Loose leaf")]));

                if (query.Formats.Length > 0 && useRelewise)
                {
                    // Keep the other facets disjunctive by filtering on the full catalogue's format IDs.
                    var ids = formats.Where(pair => pair.Value.Overlaps(query.Formats))
                        .Select(pair => pair.Key.ToString("D")).ToArray();
                    filters.Add(new KeywordFilter(IdField, ids, false));
                    result = await Search(skip, query.PageSize);
                }

                if (query.Formats.Length > 0 && query.Sort is "price-asc" or "price-desc")
                {
                    // Relewise's product price may belong to a different format. Sort all eligible
                    // hits by the pack shown on the card, retaining the provider's facet counts.
                    var prices = new Dictionary<Guid, decimal>();
                    foreach (var hit in hits)
                    {
                        if (!query.Formats.Any(format => Matches(hit.Id, format)) ||
                            await contentCache.GetByIdAsync(hit.Id) is not ProductPage product) continue;

                        HttpContext.RequestAborted.ThrowIfCancellationRequested();
                        var pack = await DisplayPackAsync(product, product.Children<ProductVariant>().ToList(), query.Formats);
                        prices[hit.Id] = (pack.Second ?? await product.CalculatePriceAsync()).WithTax;
                    }
                    var ordered = hits.Where(hit => prices.ContainsKey(hit.Id))
                        .OrderBy(hit => query.Sort == "price-asc" ? prices[hit.Id] : -prices[hit.Id])
                        .ThenBy(hit => hit.Id);
                    result = new SearchResult(prices.Count, ordered.Skip(skip).Take(query.PageSize).ToArray(), result.Facets, []);
                }
                else if (query.Formats.Length == 0 || !useRelewise)
                {
                    if (query.Formats.Length > 0)
                        hits.RemoveAll(hit => !query.Formats.Any(format => Matches(hit.Id, format)));
                    result = new SearchResult(hits.Count, hits.Skip(skip).Take(query.PageSize).ToArray(), result.Facets, []);
                }
            }
        }
        catch (Exception error) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogError(error, "Unable to load the product listing for page {PageKey}", currentPage.Key);
            if (ProductListingRequest.IsFragment(Request))
                HttpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

            return View("Default", new ProductListing(query, isSearch, currency != null, 0, [], [], Failed: true));
        }

        var products = new List<IProductPage>();
        foreach (var document in result.Documents)
        {
            if (await contentCache.GetByIdAsync(document.Id) is IProductPage product)
                products.Add(product);
        }

        foreach (var setting in settings)
        {
            ListingFacet group;
            if (setting.Field == BrandField)
                group = await ReadKeywordFacetAsync(result, BrandField, "Brand", CollectionPage.ModelTypeAlias, query.Brands);
            else if (setting.Field == CategoryField)
                group = await ReadKeywordFacetAsync(result, CategoryField, "Category", CategoryPage.ModelTypeAlias, query.Categories);
            else if (setting.Field == TastingNotesField)
            {
                var counts = FacetValues(result, TastingNotesField).OfType<KeywordFacetValue>()
                    .ToDictionary(value => value.Key, value => value.Count);
                var options = TastingFlightProfiles.Profiles.Keys.Select(note => new ListingOption(
                    note, note, counts.GetValueOrDefault(note), query.TastingNotes.Contains(note))).ToArray();
                group = new ListingFacet(TastingNotesField, "Tasting Notes", options);
            }
            else
            {
                var counts = FacetValues(result, PriceField).OfType<DecimalRangeFacetValue>().ToDictionary(value => value.Key, value => value.Count);
                var symbol = currency!.Code == "GBP" ? "£" : currency.Code + " ";
                var options = setting.Bands?.Select(band => new ListingOption(
                    band.Key, string.Format(CultureInfo.CurrentCulture, band.Label, symbol),
                    counts.GetValueOrDefault(band.Key), query.Prices.Contains(band.Key))).ToArray() ?? [];
                group = new ListingFacet(PriceField, "Price", options, SliderMaximum: setting.SliderMaximum, CurrencySymbol: symbol);
            }
            if (isSearch && setting.Field == TastingNotesField) groups.Insert(0, group);
            else groups.Add(group with { Limit = setting.Limit });
        }

        return View("Default", new ProductListing(query, isSearch, currency != null, result.Total, products, groups));
    }

    public static async Task<(ProductVariant? First, IPrice? Second)> DisplayPackAsync(
        IProductPage product, List<ProductVariant> packs, string[] formats, string? removed = null)
    {
        var matching = packs.Where(p => formats.Contains(PackFormat(p.Name))).ToList();
        var choices = matching.Count > 0 ? matching : packs;
        var prices = await choices.SelectAsync(x => x.CalculatePriceAsync(product)).ToListAsync();
        return choices.Zip(prices)
            .OrderByDescending(x => removed != null && x.First.GetProductReference() == removed)
            .ThenBy(x => x.Second.WithTax).FirstOrDefault();
    }

    public static string? PackFormat(string pack)
    {
        if (Regex.IsMatch(pack, @"\b(tea ?bags?|pyramid bags?|envelopes?)\b", RegexOptions.IgnoreCase))
            return "bags";
        return Regex.IsMatch(pack, @"\bloose (leaf|tea)\b|^\d+(?:\.\d+)?k?g\b", RegexOptions.IgnoreCase) ? "loose-leaf" : null;
    }

    internal static HashSet<string> ProductFormats(ProductPage product)
    {
        if (product.Categories?.Any(category => category.Name == "Accessories") == true)
            return [];

        var formats = product.Children<ProductVariant>().Select(pack => PackFormat(pack.Name)).OfType<string>().ToHashSet();
        if (PackFormat(product.Name) is { } namedFormat)
            formats.Add(namedFormat);
        // Weights also describe powders, flowering bulbs and packets of bags.
        if (Regex.IsMatch(product.Name, @"(?<!iri )\bmatcha\b|flowering tea bulbs?|\(tea bags\)", RegexOptions.IgnoreCase))
            formats.Remove("loose-leaf");
        return formats;
    }

    private static void AddKeywordFacet(string field, string[] values, List<Facet> facets, List<Filter> filters)
    {
        facets.Add(new KeywordFacet(field));
        if (values.Length > 0)
            filters.Add(new KeywordFilter(field, values, false));
    }

    private static Sorter[] GetSorters(string sort, bool useRelewise, bool isSearch)
    {
        var name = useRelewise ? NameField : Constants.Search.FieldNames.Name;
        var relevance = new ScoreSorter(Direction.Descending);
        Sorter? primary = sort switch
        {
            "name-asc" => new KeywordSorter(name, Direction.Ascending),
            "name-desc" => new KeywordSorter(name, Direction.Descending),
            "price-asc" => new DecimalSorter(PriceField, Direction.Ascending),
            "price-desc" => new DecimalSorter(PriceField, Direction.Descending),
            _ when !useRelewise && !isSearch => new KeywordSorter(name, Direction.Ascending),
            _ => null
        };

        return primary == null ? [] : useRelewise ? [primary, relevance] : [primary];
    }

    private async Task<ListingFacet> ReadKeywordFacetAsync(
        SearchResult result, string field, string label, string alias, string[] selected)
    {
        var counts = FacetValues(result, field).OfType<KeywordFacetValue>()
            .ToDictionary(value => value.Key, value => value.Count, StringComparer.OrdinalIgnoreCase);
        var options = new List<ListingOption>();
        foreach (var key in counts.Keys.Concat(selected).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Guid.TryParse(key, out var id))
                continue;

            var isSelected = selected.Contains(key, StringComparer.OrdinalIgnoreCase);
            var content = await contentCache.GetByIdAsync(id);
            if (content?.ContentType.Alias != alias && !isSelected)
                continue;

            options.Add(new ListingOption(id.ToString("D"),
                content?.ContentType.Alias == alias ? content.Name : $"Unavailable {label.ToLowerInvariant()}",
                counts.GetValueOrDefault(key), isSelected));
        }

        return new ListingFacet(field, label, options.OrderBy(option => option.Label, StringComparer.CurrentCultureIgnoreCase).ToArray());
    }

    private static IEnumerable<FacetValue> FacetValues(SearchResult result, string field) =>
        result.Facets.FirstOrDefault(facet => facet.FieldName == field)?.Values ?? [];

    private async Task<string[]> KeepPublishedKeysAsync(string[] keys, string alias)
    {
        var matches = new List<string>();
        foreach (var key in keys)
        {
            var content = await contentCache.GetByIdAsync(Guid.Parse(key));
            if (content?.ContentType.Alias == alias)
                matches.Add(key);
        }

        return matches.ToArray();
    }
}
