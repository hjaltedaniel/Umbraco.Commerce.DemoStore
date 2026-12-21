using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore.Web.ViewComponents;

[ViewComponent]
public class FeaturedProductsViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(IPublishedContent currentPage)
    {
        var featuredProducts = currentPage.GetHomePage()?
            .Value<IEnumerable<IPublishedContent>>("featuredProducts") ?? [];

        return View("ProductList", featuredProducts.OfType<IProductPage>());
    }
}
