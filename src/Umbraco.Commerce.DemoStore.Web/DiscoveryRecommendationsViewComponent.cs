using Microsoft.AspNetCore.Mvc;
using Relewise.Client;
using Relewise.Client.DataTypes;
using Relewise.Client.Requests.Recommendations;
using Relewise.Client.Requests.Shared;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore;

public sealed class DiscoveryRecommendationsViewComponent(
    IServiceProvider services, StorefrontRecommendations recommendations) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(IPublishedContent currentPage, string location, string? term = null, bool hasFilters = false, bool personalOnly = false)
    {
        if (services.GetService<IRecommender>() is not { } recommender)
            return Content(string.Empty);

        HttpContext.Response.Headers.CacheControl = "private, no-store";
        var (user, language, currency) = await recommendations.GetRequestContextAsync(currentPage);
        var aborted = HttpContext.RequestAborted;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));

        if (!personalOnly && currentPage is SearchPage && string.IsNullOrEmpty(term))
        {
            var popular = new PopularSearchTermsRecommendationRequest(language, currency, location, user)
            {
                Settings = new() { NumberOfRecommendations = 8, TargetEntityTypes = [EntityType.Product] }
            };
            var terms = await recommendations.RequestIdsAsync(location, async () =>
                (await recommender.RecommendAsync(popular, timeout.Token))?.Recommendations?.Select(r => r.Term), aborted);
            // Show only catalogue names, never arbitrary text from a shopper’s query.
            var popularTerms = terms.ToHashSet(StringComparer.OrdinalIgnoreCase);
            popularTerms.ExceptWith(["Earl Grey", "Jasmine"]);
            var suggestions = currentPage.Root().Descendants<ProductPage>().Select(p => p.Name)
                .Where(popularTerms.Contains).Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToArray();
            if (suggestions.Length > 0)
                return View("~/Views/Partials/PopularQueries.cshtml", suggestions);
        }

        string heading = "You might like";
        IReadOnlyList<IProductPage> products = [];
        if (!string.IsNullOrWhiteSpace(term))
        {
            heading = hasFilters ? "Related teas outside your filters" : "Related to your search";
            products = await ForTermAsync(term);
            if (!hasFilters && products.Count == 0 && !timeout.IsCancellationRequested &&
                FindSpacedName(currentPage, term) is { } corrected)
            {
                heading = $"Suggestions for “{corrected}”";
                products = await ForTermAsync(corrected);
            }
        }
        else if (!personalOnly)
        {
            heading = "Recently viewed";
            products = await LoadAsync(new RecentlyViewedProductsRequest(language, currency, location, user));
        }

        if (!hasFilters && products.Count == 0 && !timeout.IsCancellationRequested)
        {
            heading = "You might like";
            products = await LoadAsync(new PersonalProductRecommendationRequest(language, currency, location, user));
        }

        return View("~/Views/Partials/ProductRecommendationPlacements.cshtml",
            new[] { new ProductRecommendationPlacement(heading, products) });

        Task<IReadOnlyList<IProductPage>> ForTermAsync(string searchTerm) =>
            LoadAsync(new SearchTermBasedProductRecommendationRequest(language, currency, location, user, searchTerm));

        async Task<IReadOnlyList<IProductPage>> LoadAsync(ProductRecommendationRequest request)
        {
            request.Settings = new()
            {
                NumberOfRecommendations = StorefrontRecommendations.PlacementSize,
                AllowFillIfNecessaryToReachNumberOfRecommendations = false
            };
            var ids = await recommendations.RequestIdsAsync(location, async () =>
                (await recommender.RecommendAsync(request, timeout.Token))?.Recommendations?.Select(r => r.ProductId), aborted);
            return await recommendations.ResolvePagesAsync<IProductPage>(ids, currentPage);
        }
    }

    private static string? FindSpacedName(IPublishedContent currentPage, string term)
    {
        if (term.Length < 6 || !term.All(char.IsLetter))
            return null;

        // Only repair a missing space and at most one changed letter in a unique catalogue name.
        var letters = term.ToUpperInvariant();
        var matches = currentPage.Root().Descendants<ProductPage>().Select(p => p.Name)
            .Where(name => name.Contains(' '))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(name =>
            {
                var compact = name.Replace(" ", "").ToUpperInvariant();
                return compact.Length == letters.Length && compact.Zip(letters).Count(pair => pair.First != pair.Second) <= 1;
            })
            .Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
}
