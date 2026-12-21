using Microsoft.AspNetCore.Mvc;
using Relewise.Client;
using Relewise.Client.DataTypes;
using Relewise.Client.Requests.Filters;
using Relewise.Client.Requests.Recommendations;
using Relewise.Integrations.Umbraco;
using Umbraco.Commerce.DemoStore.Models;
using static Umbraco.Commerce.DemoStore.StorefrontRecommendations;

namespace Umbraco.Commerce.DemoStore;

public sealed record ProductRecommendationPlacement(string Heading, IReadOnlyList<IProductPage> Products);

public sealed class ProductRecommendationsViewComponent(
    IServiceProvider services,
    StorefrontRecommendations recommendations) : ViewComponent
{
    private const string Location = "Product details page";

    public async Task<IViewComponentResult> InvokeAsync(IProductPage currentPage)
    {
        if (services.GetService<IRecommender>() is not { } recommender)
        {
            return Content(string.Empty);
        }

        HttpContext.Response.Headers.CacheControl = "private, no-store";
        var (user, language, currency) = await recommendations.GetRequestContextAsync(currentPage);
        var configuration = services.GetRequiredService<RelewiseUmbracoConfiguration>();
        var seed = new ProductAndVariantId(configuration.GetContentId(currentPage));
        var cancellationToken = HttpContext.RequestAborted;

        var purchasedWith = RequestIdsAsync("purchased with", new PurchasedWithProductRequest(language, currency, Location, user, seed));
        var viewedAfter = RequestIdsAsync("viewed after viewing", new ProductsViewedAfterViewingProductRequest(language, currency, Location, user, seed));

        return View("~/Views/Partials/ProductRecommendationPlacements.cshtml", new ProductRecommendationPlacement[]
        {
            new("Frequently bought together", await recommendations.ResolvePagesAsync<IProductPage>(await purchasedWith, currentPage)),
            new("Shoppers also viewed", await recommendations.ResolvePagesAsync<IProductPage>(await viewedAfter, currentPage))
        });

        Task<IEnumerable<string>> RequestIdsAsync(string placement, ProductRecommendationRequest request)
        {
            request.Settings = new()
            {
                // Allow for results that do not resolve to a storefront product page.
                NumberOfRecommendations = PlacementSize * 2,
                AllowFillIfNecessaryToReachNumberOfRecommendations = true
            };
            request.Filters = new FilterCollection(new ProductIdFilter(seed.ProductId, negated: true));

            return recommendations.RequestIdsAsync(placement, async () =>
                (await recommender.RecommendAsync(request, cancellationToken))?.Recommendations?.Select(result => result.ProductId),
                cancellationToken);
        }
    }
}
