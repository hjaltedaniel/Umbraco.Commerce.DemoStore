using Microsoft.AspNetCore.Mvc;
using Relewise.Client;
using Relewise.Client.DataTypes;
using Relewise.Client.Requests.Filters;
using Relewise.Client.Requests.Search;
using Relewise.Client.Search;
using Relewise.Integrations.Umbraco;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Commerce.DemoStore.Models;

namespace Umbraco.Commerce.DemoStore;

[ApiController]
[Route("shop/engagement/{key:guid}")]
[ResponseCache(NoStore = true)]
public sealed class EngagementController(IPublishedContentCache pages, StorefrontRecommendations recommendations,
    ILogger<EngagementController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Read(Guid key, CancellationToken aborted)
    {
        var page = await pages.GetByIdAsync(key);
        if (page is not (IProductPage or StandardPage) ||
            HttpContext.RequestServices.GetService<ISearcher>() is not { } searcher)
            return NotFound();

        var id = key.ToString("D");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            var (user, language, currency) = await recommendations.GetRequestContextAsync(page);
            if (page is IProductPage)
            {
                var request = new ProductSearchRequest(language, currency, user, "Product feedback", null, 0, 1)
                {
                    Filters = new FilterCollection(new ProductIdFilter(id, false)),
                    Settings = new() { SelectedProductProperties = new() { UserEngagement = true } }
                };
                var data = (await searcher.SearchAsync(request, timeout.Token)).Results?.FirstOrDefault()?.UserEngagement;
                return Ok(new { sentiment = data?.Sentiment?.ToString(), favorite = data?.IsFavorite == true });
            }

            var content = new ContentSearchRequest(language, currency, user, "Content feedback", null, 0, 1)
            {
                Filters = new FilterCollection(new ContentIdFilter(id, false)),
                Settings = new() { SelectedContentProperties = new() { UserEngagement = true } }
            };
            var engagement = (await searcher.SearchAsync(content, timeout.Token)).Results?.FirstOrDefault()?.UserEngagement;
            return Ok(new { sentiment = engagement?.Sentiment?.ToString(), favorite = engagement?.IsFavorite == true });
        }
        catch (Exception exception) when (!aborted.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Could not read engagement for {Key}", key);
            return StatusCode(503);
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Guid key, [FromForm] string change, CancellationToken aborted)
    {
        if (change is not ("Like" or "Dislike" or "Neutral" or "Favorite" or "Unfavorite"))
            return BadRequest();

        var page = await pages.GetByIdAsync(key);
        if (page is not (IProductPage or StandardPage) ||
            HttpContext.RequestServices.GetService<ITracker>() is not { } tracker)
            return NotFound();

        var user = await HttpContext.RequestServices.GetRequiredService<IRelewiseUserLocator>().GetUserAsync();
        var id = key.ToString("D");
        bool? favorite = change switch { "Favorite" => true, "Unfavorite" => false, _ => null };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            if (page is IProductPage)
            {
                var data = new ProductEngagement.Data(favorite == null
                    ? Enum.Parse<ProductEngagement.Data.SentimentKind>(change) : null, favorite);
                await tracker.TrackAsync(new ProductEngagement(user, new ProductAndVariantId(id, null), data), timeout.Token);
            }
            else
            {
                var data = new ContentEngagement.Data(favorite == null
                    ? Enum.Parse<ContentEngagement.Data.SentimentKind>(change) : null, favorite);
                await tracker.TrackAsync(new ContentEngagement(user, id, data), timeout.Token);
            }
            return NoContent();
        }
        catch (Exception exception) when (!aborted.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Could not save engagement for {Key}", key);
            return StatusCode(503);
        }
    }
}
