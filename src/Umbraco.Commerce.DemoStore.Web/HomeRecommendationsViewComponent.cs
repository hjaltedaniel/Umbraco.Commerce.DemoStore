using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Relewise.Client;
using Relewise.Client.DataTypes;
using Relewise.Client.Requests.Recommendations;
using Relewise.Client.Requests.Shared;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore;

public sealed record HomeRecommendationPlacement(
    string Heading,
    IReadOnlyList<IPublishedContent>? Pages = null,
    IReadOnlyList<IProductPage>? Products = null,
    IReadOnlyList<(string Text, string Url)>? SearchLinks = null);

public sealed class HomeRecommendationsViewComponent(
    IServiceProvider services,
    StorefrontRecommendations recommendations) : ViewComponent
{
    private const string Location = "Front page";
    private const string PopularProducts = "Popular Products";
    private const string PopularCategories = "Popular Product Categories";
    private const string PopularBrands = "Popular Brands";
    private const string PopularContent = "Popular Content";
    private const string PopularSearchTerms = "Popular Search Terms";
    private static readonly TimeSpan PopularityWindow = TimeSpan.FromDays(14);

    public async Task<IViewComponentResult> InvokeAsync(HomePage currentPage)
    {
        if (currentPage.Value<BlockListModel>("recommendations") is not { Count: > 0 } blocks
            || services.GetService<IRecommender>() is not { } recommender)
        {
            return Content(string.Empty);
        }

        HttpContext.Response.Headers.CacheControl = "private, no-store";
        var (user, language, currency) = await recommendations.GetRequestContextAsync(currentPage);
        var cancellationToken = HttpContext.RequestAborted;

        var requests = blocks
            .Where(block => block.Content.ContentType.Alias == "recommendation")
            .Select(block => (
                Type: block.Content.Value<string>("type"),
                Take: Math.Clamp(block.Content.Value<int?>("take") ?? StorefrontRecommendations.PlacementSize, 1, 10)))
            .Select(block => (block.Type, block.Take, Results: recommendations.RequestIdsAsync(
                block.Type ?? "homepage placement", () => GetResultsAsync(block.Type, block.Take), cancellationToken)))
            .ToArray();

        var placements = new List<HomeRecommendationPlacement>();
        foreach (var (type, take, results) in requests)
        {
            var values = await results;
            switch (type)
            {
                case PopularProducts:
                    placements.Add(new("Popular products", Products:
                        await recommendations.ResolvePagesAsync<IProductPage>(values, currentPage, take)));
                    break;
                case PopularCategories:
                    placements.Add(new("Popular categories",
                        await recommendations.ResolvePagesAsync<CategoryPage>(values, currentPage, take)));
                    break;
                case PopularBrands:
                    placements.Add(new("Popular brands",
                        await recommendations.ResolvePagesAsync<CollectionPage>(values, currentPage, take)));
                    break;
                case PopularContent:
                    placements.Add(new("Popular content",
                        await recommendations.ResolvePagesAsync<StandardPage>(values, currentPage, take)));
                    break;
                case PopularSearchTerms when currentPage.GetSearchPage()?.Url() is { Length: > 0 } searchUrl && searchUrl != "#":
                    var links = values.Where(term => !string.IsNullOrWhiteSpace(term))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Take(take)
                        .Select(term => (term, QueryHelpers.AddQueryString(searchUrl, "q", term)))
                        .ToArray();
                    placements.Add(new("Popular searches", SearchLinks: links));
                    break;
            }
        }

        return View(placements);

        async Task<IEnumerable<string>?> GetResultsAsync(string? type, int take)
        {
            switch (type)
            {
                case PopularProducts:
                    var products = new PopularProductsRequest(language, currency, Location, user,
                        PopularityTypes.MostViewed, PopularityWindow)
                    {
                        Settings = new() { NumberOfRecommendations = take }
                    };
                    return (await recommender.RecommendAsync(products, cancellationToken))?.Recommendations?.Select(result => result.ProductId);
                case PopularCategories:
                    var categories = new PopularProductCategoriesRecommendationRequest(language, currency, Location, user,
                        new ProductCategoryRecommendationWeights(productPurchases: 0), PopularityWindow)
                    {
                        Settings = new() { NumberOfRecommendations = take }
                    };
                    return (await recommender.RecommendAsync(categories, cancellationToken))?.Recommendations?.Select(result => result.CategoryId);
                case PopularBrands:
                    var brands = new PopularBrandsRecommendationRequest(language, currency, Location, user,
                        new BrandRecommendationWeights(productPurchases: 0), PopularityWindow)
                    {
                        Settings = new() { NumberOfRecommendations = take }
                    };
                    return (await recommender.RecommendAsync(brands, cancellationToken))?.Recommendations?.Select(result => result.Id);
                case PopularContent:
                    var content = new PopularContentsRequest(language, currency, Location, user, PopularityWindow)
                    {
                        Settings = new() { NumberOfRecommendations = take }
                    };
                    return (await recommender.RecommendAsync(content, cancellationToken))?.Recommendations?.Select(result => result.ContentId);
                case PopularSearchTerms:
                    var terms = new PopularSearchTermsRecommendationRequest(language, currency, Location, user)
                    {
                        Settings = new() { NumberOfRecommendations = take, TargetEntityTypes = [EntityType.Product] }
                    };
                    return (await recommender.RecommendAsync(terms, cancellationToken))?.Recommendations?.Select(result => result.Term);
                default:
                    return [];
            }
        }
    }
}
