using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;
using Relewise.Integrations.Umbraco.Mapping;
using Umbraco.Commerce.DemoStore.Models;

namespace Umbraco.Commerce.DemoStore;

internal sealed class CollectionBrandMapper(RelewiseUmbracoConfiguration configuration) : IEntityMapper<Product>
{
    public Task MapAsync(EntityMappingContext<Product> context, CancellationToken cancellationToken)
    {
        if (context.PublishedContent is IProductPage product && product.GetCollectionPage() is { } collection)
        {
            context.Entity.Brand = new Brand(configuration.GetContentId(collection));
        }

        return Task.CompletedTask;
    }
}
