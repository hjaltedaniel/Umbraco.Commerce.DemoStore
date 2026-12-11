using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Search;
using Umbraco.Cms.Core.Services;
using Umbraco.Commerce.DemoStore.Web.Extensions;

namespace Umbraco.Commerce.DemoStore.Web.ViewComponents;

[ViewComponent]
public class ProductListByCategoryViewComponent(
    [FromKeyedServices("catalog-browsing")] ISearcher searcher,
    IPublishedContentCache publishedContentCache,
    IContentTypeService contentTypeService)
    : ProductViewComponentBase(searcher, publishedContentCache, contentTypeService)
{
    public async Task<IViewComponentResult> InvokeAsync(Guid categoryKey)
    {
        var p = Request.Query.GetInt("p", 1);
        var ps = Request.Query.GetInt("ps", 12);
        var model = await GetPagedProductsAsync(null, categoryKey, p, ps);
        return View("PagedProductList", model);
    }
}
