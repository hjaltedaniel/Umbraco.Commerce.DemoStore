using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Commerce.Core.Models;
using StoreProductVariant = Umbraco.Commerce.DemoStore.Models.ProductVariant;

namespace Umbraco.Commerce.DemoStore;

internal sealed class RelewiseOrderLineIds(IContentService contentService, RelewiseUmbracoConfiguration configuration)
{
    public ProductAndVariantId Resolve(OrderLineReadOnly line)
    {
        var product = GetContent(line.ProductReference);
        var variant = GetContent(line.ProductVariantReference);
        var productId = product is null ? line.ProductReference : configuration.GetContentId(product);
        var variantId = variant is null ? line.ProductVariantReference : configuration.GetContentId(variant);

        // Commerce can sell a child variant as a product, while Relewise indexes it under its parent.
        if (product?.ContentType.Alias == StoreProductVariant.ModelTypeAlias
            && contentService.GetById(product.ParentId) is { } parent)
        {
            variantId = productId;
            productId = configuration.GetContentId(parent);
        }

        return new ProductAndVariantId(productId, string.IsNullOrWhiteSpace(variantId) ? null : variantId);
    }

    private IContent? GetContent(string? reference) =>
        Guid.TryParse(reference, out var key) ? contentService.GetById(key) : null;
}
