using System.Globalization;
using Microsoft.AspNetCore.Http.Extensions;

namespace Umbraco.Commerce.DemoStore;

public sealed record ProductListingRequest(
    string Path, string Term, string Sort, int Page, int PageSize,
    string[] Brands, string[] Categories, string[] Prices)
{
    internal const string Provider = "relewise-storefront-listing";
    private const string FragmentType = "text/vnd.blendid.product-listing+html";

    internal static readonly (string Key, string Label, decimal? Min, decimal? Max)[] PriceBands =
    [
        ("under-10", "Under {0}10", null, 10),
        ("10-20", "{0}10–{0}19.99", 10, 20),
        ("20-50", "{0}20–{0}49.99", 20, 50),
        ("50-plus", "{0}50 and over", 50, null)
    ];

    public static bool IsFragment(HttpRequest request) =>
        request.GetTypedHeaders().Accept.Any(value => value.MediaType.Equals(FragmentType, StringComparison.OrdinalIgnoreCase));

    public static void SetResponseHeaders(HttpContext context)
    {
        context.Response.Headers.Append("Vary", "Accept");
        context.Response.Headers.CacheControl = "private, no-store";
        if (IsFragment(context.Request))
        {
            context.Response.ContentType = $"{FragmentType}; charset=utf-8";
        }
    }

    internal static ProductListingRequest Read(HttpRequest request, bool isSearch, bool brands, bool categories, bool prices)
    {
        var query = request.Query;
        var sort = query["sort"].ToString() switch
        {
            "name-asc" => "name-asc",
            "name-desc" => "name-desc",
            "price-asc" when prices => "price-asc",
            "price-desc" when prices => "price-desc",
            _ => "relevance"
        };

        return new ProductListingRequest(
            (request.PathBase + request.Path).Value ?? "/",
            isSearch ? query["q"].ToString().Trim() : "",
            sort,
            ReadInt(query, "p", 1, int.MaxValue / 48),
            ReadInt(query, "ps", 12, 48),
            brands ? ReadKeys(query, "brand") : [],
            categories ? ReadKeys(query, "category") : [],
            prices ? PriceBands.Where(band => query["price"].Contains(band.Key)).Select(band => band.Key).ToArray() : []);
    }

    public string Url(int page = 1, bool clearFilters = false)
    {
        var query = new QueryBuilder();
        if (Term.Length > 0) query.Add("q", Term);
        if (Sort != "relevance") query.Add("sort", Sort);
        if (PageSize != 12) query.Add("ps", PageSize.ToString(CultureInfo.InvariantCulture));
        if (page > 1) query.Add("p", page.ToString(CultureInfo.InvariantCulture));
        if (!clearFilters)
        {
            foreach (var value in Brands) query.Add("brand", value);
            foreach (var value in Categories) query.Add("category", value);
            foreach (var value in Prices) query.Add("price", value);
        }

        return Path + query.ToQueryString();
    }

    private static int ReadInt(IQueryCollection query, string name, int fallback, int max) =>
        int.TryParse(query[name], NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value >= 1 && value <= max
            ? value
            : fallback;

    private static string[] ReadKeys(IQueryCollection query, string name) =>
        query[name].Select(value => Guid.TryParse(value, out var key) ? key.ToString("D") : null)
            .OfType<string>().Distinct().ToArray();
}

internal sealed record ListingCurrency(string Code);
