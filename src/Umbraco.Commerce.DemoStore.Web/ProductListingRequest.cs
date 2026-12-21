using System.Globalization;
using Microsoft.AspNetCore.Http.Extensions;

namespace Umbraco.Commerce.DemoStore;

public sealed record ProductListingRequest(
    string Path, string Term, string Sort, int Page, int PageSize,
    string[] Brands, string[] Categories, string[] Prices, string[] Formats, string[] TastingNotes)
{
    public int? MinPrice { get; init; }
    public int? MaxPrice { get; init; }
    public bool HasPriceRange => MinPrice != null || MaxPrice != null;
    public bool ShopAll { get; init; }

    internal const string Provider = "relewise-storefront-listing";
    private const string FragmentType = "text/vnd.blendid.product-listing+html";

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

    internal static ProductListingRequest Read(HttpRequest request, bool isSearch, FacetSetting[] settings, bool prices)
    {
        var query = request.Query;
        bool Enabled(string field) => settings.Any(setting => setting.Field == field);
        var price = settings.FirstOrDefault(setting => setting.Field == "price");
        var maximum = price?.SliderMaximum ?? 0;
        var min = ReadInt(query, "minPrice", 0, maximum);
        var max = ReadInt(query, "maxPrice", maximum, maximum);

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
            Enabled("brand") ? ReadKeys(query, "brand") : [],
            Enabled("category") ? ReadKeys(query, "category") : [],
            price?.Bands?.Where(band => query["price"].Contains(band.Key)).Select(band => band.Key).ToArray() ?? [],
            isSearch ? query["format"].OfType<string>().Where(value => value is "bags" or "loose-leaf").Distinct().ToArray() : [],
            Enabled("tastingNotes") ? TastingFlightProfiles.Profiles.Keys.Where(note => query["tastingNotes"].Contains(note)).ToArray() : [])
        {
            MinPrice = min > 0 && min <= max ? min : null,
            MaxPrice = max < maximum && min <= max ? max : null
        };
    }

    public string Url(int page = 1, bool clearFilters = false)
    {
        var query = new QueryBuilder();
        if (ShopAll) query.Add("shop", "all");
        if (Term.Length > 0) query.Add("q", Term);
        if (Sort != "relevance") query.Add("sort", Sort);
        if (PageSize != 12) query.Add("ps", PageSize.ToString(CultureInfo.InvariantCulture));
        if (page > 1) query.Add("p", page.ToString(CultureInfo.InvariantCulture));
        if (!clearFilters)
        {
            foreach (var value in Brands) query.Add("brand", value);
            foreach (var value in Categories) query.Add("category", value);
            foreach (var value in Formats) query.Add("format", value);
            foreach (var value in TastingNotes) query.Add("tastingNotes", value);
            if (MinPrice is { } min) query.Add("minPrice", min.ToString(CultureInfo.InvariantCulture));
            if (MaxPrice is { } max) query.Add("maxPrice", max.ToString(CultureInfo.InvariantCulture));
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
