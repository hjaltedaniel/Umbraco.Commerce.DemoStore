using Umbraco.Cms.Web.Common;
using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore;

public static class PackImages
{
    // Nemi's primary catalogue photos show loose leaf. The bag photos live separately in Media.
    public static string? PackImage(this IProductPage product, UmbracoHelper umbraco, string? pack, int size)
    {
        if (pack?.Contains("tea bags", StringComparison.OrdinalIgnoreCase) == true)
        {
            var key = product.Sku switch
            {
                "NM001" => "79e9780a-01f0-449f-ba53-070091fae128",
                "NM002" => "761582fa-1b8a-454e-b319-cf35c581975a",
                _ => null
            };
            if (key != null && umbraco.Media(Guid.Parse(key)) is { } image)
                return image.GetCropUrl(size, size);
        }
        return product.GetPrimaryImage()?.GetCropUrl(size, size);
    }
}
