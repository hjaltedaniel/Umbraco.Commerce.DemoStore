using Microsoft.AspNetCore.Mvc;
using Relewise.Client.Requests.Filters;
using Relewise.Client.Requests.Search;
using Relewise.Client.Search;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Web.Common;
using Umbraco.Commerce.DemoStore.Models;

namespace Umbraco.Commerce.DemoStore;

[ApiController]
[Route("shop/favorites")]
[ResponseCache(NoStore = true)]
public sealed class FavoritesController(UmbracoHelper umbraco, StorefrontRecommendations recommendations,
    ILogger<FavoritesController> logger) : Controller
{
    [HttpGet("/favorites/")]
    public IActionResult Index() => umbraco.ContentAtRoot().OfType<HomePage>().FirstOrDefault() is { } home
        ? View("~/Views/Favorites.cshtml", home)
        : NotFound();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Items([FromForm] string[]? keys, CancellationToken aborted)
    {
        if (umbraco.ContentAtRoot().OfType<HomePage>().FirstOrDefault() is not { } home)
            return NotFound();

        var ids = new List<string>();
        if (HttpContext.RequestServices.GetService<ISearcher>() is { } searcher)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(aborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                var (user, language, currency) = await recommendations.GetRequestContextAsync(home);
                const int size = 100;
                for (var skip = 0; ; )
                {
                    var request = new ProductSearchRequest(language, currency, user, "Favorites", null, skip, size)
                    {
                        Filters = new FilterCollection(new ProductEngagementFilter(null, true, false))
                    };
                    var response = await searcher.SearchAsync(request, timeout.Token);
                    if (response.Results is not { Length: > 0 } products) break;
                    ids.AddRange(products.Select(product => product.ProductId));
                    skip += products.Length;
                    if (skip >= response.Hits) break;
                }
                for (var skip = 0; ; )
                {
                    var request = new ContentSearchRequest(language, currency, user, "Favorites", null, skip, size)
                    {
                        Filters = new FilterCollection(new ContentEngagementFilter(null, true, false))
                    };
                    var response = await searcher.SearchAsync(request, timeout.Token);
                    if (response.Results is not { Length: > 0 } contents) break;
                    ids.AddRange(contents.Select(content => content.ContentId));
                    skip += contents.Length;
                    if (skip >= response.Hits) break;
                }
            }
            catch (Exception exception) when (!aborted.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not load favorites");
                return StatusCode(503);
            }
        }
        else
        {
            ids.AddRange(keys ?? []);
        }

        var pages = await recommendations.ResolvePagesAsync<IPublishedContent>(ids, home, ids.Count);
        return PartialView("~/Views/Partials/FavoriteItems.cshtml",
            pages.Where(page => page is IProductPage or StandardPage).ToArray());
    }
}
