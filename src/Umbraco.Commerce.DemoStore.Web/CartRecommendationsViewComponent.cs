using Microsoft.AspNetCore.Mvc;
using Relewise.Client;
using Relewise.Client.Requests.Filters;
using Relewise.Client.Requests.Recommendations;
using Relewise.Integrations.Umbraco.Commerce;
using Umbraco.Commerce.Core.Models;
using Umbraco.Commerce.DemoStore.Models;

namespace Umbraco.Commerce.DemoStore;

public sealed class CartRecommendationsViewComponent(
    IServiceProvider services,
    StorefrontRecommendations recommendations) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(CartPage currentPage, OrderReadOnly order, Guid? pack = null)
    {
        if (order.OrderLines.Count == 0 || services.GetService<IRecommender>() is not { } recommender)
        {
            return Content(string.Empty);
        }

        HttpContext.Response.Headers.CacheControl = "private, no-store";
        var orderLineIds = services.GetRequiredService<IRelewiseOrderLineIdResolver>();
        var seeds = order.OrderLines.Select(orderLineIds.Resolve)
            .DistinctBy(id => (id.ProductId, id.VariantId))
            .ToArray();
        var basketProductIds = seeds.Select(id => id.ProductId).ToHashSet(StringComparer.Ordinal);
        var (user, language, currency) = await recommendations.GetRequestContextAsync(currentPage, order.CurrencyId);
        ProductRecommendationRequest request;
        if (pack.HasValue)
        {
            var line = order.OrderLines.FirstOrDefault(l => l.ProductReference == pack.Value.ToString());
            if (line == null) return Content(string.Empty);
            request = new PurchasedWithProductRequest(language, currency, "Add to basket powerstep", user,
                orderLineIds.Resolve(line));
        }
        else
        {
            request = new PurchasedWithMultipleProductsRequest(language, currency, "Basket page", user, seeds);
        }
        request.Settings = new()
        {
            NumberOfRecommendations = StorefrontRecommendations.PlacementSize,
            AllowFillIfNecessaryToReachNumberOfRecommendations = true
        };
        request.Filters = new FilterCollection(new ProductIdFilter(basketProductIds, negated: true));

        var cancellationToken = HttpContext.RequestAborted;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        var ids = await recommendations.RequestIdsAsync(pack.HasValue ? "powerstep" : "basket", async () =>
            (await recommender.RecommendAsync(request, timeout.Token))?.Recommendations?
                .Select(result => result.ProductId)
                .Where(id => !basketProductIds.Contains(id)), cancellationToken);
        var products = await recommendations.ResolvePagesAsync<IProductPage>(ids, currentPage);

        if (pack.HasValue) return View("~/Views/Partials/Powerstep.cshtml", products);

        return View("~/Views/Partials/ProductRecommendationPlacements.cshtml",
            new[] { new ProductRecommendationPlacement("You might also like", products) });
    }
}
