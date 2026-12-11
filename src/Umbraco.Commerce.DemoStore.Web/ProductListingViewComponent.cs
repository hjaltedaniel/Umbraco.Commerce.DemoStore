using System.Globalization;
using Microsoft.AspNetCore.Mvc;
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
using Umbraco.Commerce.Core.Services;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore;

public sealed record ListingOption(string Value, string Label, long Count, bool Selected);
public sealed record ListingFacet(string Name, string Label, IReadOnlyList<ListingOption> Options);
public sealed record ProductListing(
    ProductListingRequest Query, bool IsSearch, bool CanSortByPrice, long Total,
    IReadOnlyList<IProductPage> Products, IReadOnlyList<ListingFacet> Facets, bool Failed = false)
{
    public long TotalPages => (Total + Query.PageSize - 1) / Query.PageSize;
    public bool HasFilters => Facets.Any(facet => facet.Options.Any(option => option.Selected));
}

public sealed class ProductListingViewComponent(
    ISearcherResolver searchers,
    IPublishedContentCache contentCache,
    IContentTypeService contentTypes,
    ICurrencyService currencies,
    IServiceProvider services,
    ILogger<ProductListingViewComponent> logger) : ViewComponent
{
    internal const string BrandField = "brand";
    internal const string CategoryField = "category";
    internal const string NameField = "productName";
    internal const string PriceField = "price";

    public async Task<IViewComponentResult> InvokeAsync(IPublishedContent currentPage)
    {
        var isSearch = currentPage is SearchPage;
        var listingSearcher = searchers.GetSearcher(ProductListingRequest.Provider);
        var useRelewise = listingSearcher != null;
        var showBrands = useRelewise && currentPage is not CollectionPage;
        var showCategories = useRelewise && currentPage is not CategoryPage;
        var currencyId = useRelewise && currentPage.GetStore() is { } store
            ? (await currentPage.GetCurrentOrderAsync())?.CurrencyId ?? store.BaseCurrencyId
            : null;
        var currency = currencyId is { } id
            ? await currencies.GetCurrencyAsync(id)
            : null;
        var query = ProductListingRequest.Read(Request, isSearch, showBrands, showCategories, currency != null);

        if (isSearch && query.Term.Length == 0)
        {
            return View("Default", new ProductListing(query, true, false, 0, [], []));
        }

        query = query with
        {
            Brands = await KeepPublishedKeysAsync(query.Brands, CollectionPage.ModelTypeAlias),
            Categories = await KeepPublishedKeysAsync(query.Categories, CategoryPage.ModelTypeAlias)
        };

        var filters = new List<Filter>();
        var facets = new List<Facet>();
        if (useRelewise)
        {
            var configuration = services.GetRequiredService<RelewiseUmbracoConfiguration>();
            if (currentPage is CollectionPage)
                filters.Add(new KeywordFilter(BrandField, [configuration.GetContentId(currentPage)], false));
            if (currentPage is CategoryPage)
                filters.Add(new KeywordFilter(CategoryField, [configuration.GetContentId(currentPage)], false));
            if (showBrands)
                AddKeywordFacet(BrandField, query.Brands, facets, filters);
            if (showCategories)
                AddKeywordFacet(CategoryField, query.Categories, facets, filters);
            if (currency != null)
            {
                HttpContext.Features.Set(new ListingCurrency(currency.Code));
                facets.Add(new DecimalRangeFacet(PriceField, ProductListingRequest.PriceBands
                    .Select(band => new DecimalRangeFacetRange(band.Key, band.Min, band.Max)).ToArray()));
                if (query.Prices.Length > 0)
                    filters.Add(new DecimalRangeFilter(PriceField, ProductListingRequest.PriceBands
                        .Where(band => query.Prices.Contains(band.Key))
                        .Select(band => new DecimalRangeFilterRange(band.Min, band.Max)).ToArray(), false));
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
        try
        {
            result = searcher == null
                ? throw new InvalidOperationException("The product listing search provider is unavailable.")
                : await searcher.SearchAsync(index, query: isSearch ? query.Term : null, filters: filters, facets: facets,
                    sorters: sorters, culture: CultureInfo.CurrentUICulture.Name, skip: (query.Page - 1) * query.PageSize,
                    take: query.PageSize, cancellationToken: HttpContext.RequestAborted);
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

        var groups = new List<ListingFacet>();
        if (showBrands)
            groups.Add(await ReadKeywordFacetAsync(result, BrandField, "Brand", CollectionPage.ModelTypeAlias, query.Brands));
        if (showCategories)
            groups.Add(await ReadKeywordFacetAsync(result, CategoryField, "Category", CategoryPage.ModelTypeAlias, query.Categories));
        if (currency != null)
        {
            var counts = FacetValues(result, PriceField).OfType<DecimalRangeFacetValue>().ToDictionary(value => value.Key, value => value.Count);
            var symbol = currency.Code == "GBP" ? "£" : currency.Code + " ";
            var options = ProductListingRequest.PriceBands.Select(band => new ListingOption(
                band.Key, string.Format(CultureInfo.CurrentCulture, band.Label, symbol),
                counts.GetValueOrDefault(band.Key), query.Prices.Contains(band.Key))).ToArray();
            groups.Add(new ListingFacet(PriceField, "Price", options));
        }

        return View("Default", new ProductListing(query, isSearch, currency != null, result.Total, products, groups));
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
