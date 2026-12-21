using Microsoft.AspNetCore.Mvc;
using Relewise.Client.Requests.Search;
using Relewise.Client.Search;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore;

public sealed record LiveSearchResults(
    string Term, string Query, string[] Suggestions, bool Catalogue, IReadOnlyList<IProductPage> Products,
    long Total, JournalStory[] Stories, bool Failed);

public sealed class LiveSearchViewComponent(
    IServiceProvider services, StorefrontRecommendations recommendations, TeaJournal journal,
    ILogger<LiveSearchViewComponent> logger) : ViewComponent
{
    private const string Location = "Search overlay";

    public async Task<IViewComponentResult> InvokeAsync(SearchPage currentPage, bool selected = false)
    {
        var term = Request.Query["q"].ToString().Trim();
        var query = term;
        string[] suggestions = [];
        var catalogue = false;
        HttpContext.Response.Headers.CacheControl = "private, no-store";
        if (term.Length == 0)
            return Render([], 0, [], false);
        if (services.GetService<ISearcher>() is not { } searcher)
            return Render([], 0, [], true);

        var aborted = HttpContext.RequestAborted;
        var (user, language, currency) = await recommendations.GetRequestContextAsync(currentPage);
        if (!selected)
        {
            using var predictionTimeout = CancellationTokenSource.CreateLinkedTokenSource(aborted);
            predictionTimeout.CancelAfter(TimeSpan.FromSeconds(1));
            try
            {
                var prediction = new SearchTermPredictionRequest(language, currency, user, Location, term, 5);
                var response = await searcher.PredictAsync(prediction, predictionTimeout.Token);
                suggestions = response.Predictions?.Select(p => p.Term)
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? [];
            }
            catch (Exception exception) when (!aborted.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not load predictions for the search overlay.");
            }

            if (suggestions.Length == 0)
            {
                catalogue = true;
                suggestions = currentPage.Root().Descendants<ProductPage>().Select(p => p.Name)
                    .Where(name => name.Contains(term, StringComparison.OrdinalIgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(name => name.StartsWith(term, StringComparison.OrdinalIgnoreCase))
                    .ThenBy(name => name.Length)
                    .Take(5).ToArray();
            }

            // Only complete a prefix. A spelling alternative must not silently replace the typed search.
            if (suggestions.FirstOrDefault() is { } first && first.StartsWith(term, StringComparison.OrdinalIgnoreCase)
                && !suggestions.Contains(term, StringComparer.OrdinalIgnoreCase))
                query = first;
            suggestions = suggestions.Where(name => !name.Equals(term, StringComparison.OrdinalIgnoreCase)).ToArray();
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        JournalStory[] stories = [];
        try
        {
            var request = new ProductSearchRequest(language, currency, user, Location, query, 0, StorefrontRecommendations.PlacementSize);
            var productsTask = searcher.SearchAsync(request, timeout.Token);
            var storiesTask = journal.SearchAsync(currentPage, HttpContext, query);
            await Task.WhenAll(productsTask, storiesTask);
            stories = await storiesTask;
            var result = await productsTask;
            var products = await recommendations.ResolvePagesAsync<IProductPage>(
                result.Results?.Select(r => r.ProductId) ?? [], currentPage);
            return Render(products, result.Hits, stories, result.Hits > 0 && products.Count == 0);
        }
        catch (Exception exception) when (!aborted.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Could not load matches for the search overlay.");
            return Render([], 0, stories, true);
        }

        IViewComponentResult Render(IReadOnlyList<IProductPage> items, long count, JournalStory[] links, bool unavailable) =>
            View("~/Views/Partials/LiveSearch.cshtml", new LiveSearchResults(term, query, suggestions, catalogue, items, count, links, unavailable));
    }
}
