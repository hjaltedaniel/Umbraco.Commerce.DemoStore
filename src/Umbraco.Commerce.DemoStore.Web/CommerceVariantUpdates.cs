using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using Relewise.Client;
using Relewise.Client.DataTypes;
using Relewise.Client.Extensions;
using Relewise.Client.Requests;
using Relewise.Integrations.Umbraco;
using Relewise.Integrations.Umbraco.Mapping;
using Umbraco.Commerce.DemoStore.Models;
using ProductVariant = Relewise.Client.DataTypes.ProductVariant;

namespace Umbraco.Commerce.DemoStore;

internal sealed class CommerceVariantUpdates
{
    private readonly ConditionalWeakTable<Product, List<ProductVariant>> variantsByProduct = new();

    public void SetVariants(Product product, List<ProductVariant> variants) =>
        variantsByProduct.Add(product, variants);

    public static void MapMultiVariantProduct(
        RelewiseUmbracoOptionsBuilder options, Action<ProductMappingBuilder> configure)
    {
        // Version 19.0.0 restricts registration to one Product alias, while export and search resolve mappings by alias.
        // Build and validate the second mapping with the public API before adding it to the shared configuration.
        const string alias = MultiVariantProductPage.ModelTypeAlias;
        var additional = new RelewiseUmbracoOptionsBuilder();
        additional.MapProduct(alias, configure);
        var mappings = typeof(RelewiseUmbracoOptionsBuilder)
            .GetProperty("EntityMappings", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("The installed Relewise Umbraco package has changed its mapping registration.");
        ((IDictionary)mappings.GetValue(options)!).Add(alias, ((IDictionary)mappings.GetValue(additional)!)[alias]);
    }

    public static void ConfigureTracker(IServiceCollection services)
    {
        var clientFactory = services.Single(service => service.ServiceType == typeof(IRelewiseClientFactory));
        services.Remove(clientFactory);
        services.AddSingleton<IRelewiseClientFactory>(provider => new ClientFactory(
            (IRelewiseClientFactory)ActivatorUtilities.CreateInstance(provider, clientFactory.ImplementationType!),
            provider.GetRequiredService<CommerceVariantUpdates>()));
    }

    private sealed class ClientFactory(IRelewiseClientFactory inner, CommerceVariantUpdates updates)
        : IRelewiseClientFactory
    {
        private const string UmbracoClientName = "Relewise_UmbracoClientName";

        private readonly Lazy<ITracker> tracker = new(() =>
            new ExportTracker(inner.GetOptions<ITracker>(UmbracoClientName), updates));

        public IReadOnlyCollection<string> ClientNames => inner.ClientNames;

        bool IRelewiseClientFactory.Contains<TClient>(string? name) => inner.Contains<TClient>(name);

        RelewiseClientOptions IRelewiseClientFactory.GetOptions<TClient>(string? name) =>
            inner.GetOptions<TClient>(name);

        TClient IRelewiseClientFactory.GetClient<TClient>(string? name) =>
            name == UmbracoClientName && typeof(TClient) == typeof(ITracker)
                ? (TClient)tracker.Value
                : inner.GetClient<TClient>(name);
    }

    private sealed class ExportTracker(RelewiseClientOptions options, CommerceVariantUpdates updates)
        : Tracker(options.DatasetId, options.ApiKey, options.ServerUrl?.ToString(), options.Timeout), ITracker
    {
        Task ITracker.TrackAsync(IEnumerable<Trackable> trackables, CancellationToken cancellationToken)
        {
            var batch = trackables.ToArray();
            foreach (var update in batch.OfType<ProductUpdate>())
            {
                if (updates.variantsByProduct.TryGetValue(update.Product, out var variants))
                {
                    // Send the complete collection, even when it is empty, to remove stale variants.
                    update.Variants = variants;
                    update.VariantUpdateKind = ProductUpdate.UpdateKind.ClearAndReplace;
                    update.ReplaceExistingVariants = true;
                }
            }

            return base.TrackAsync(batch, cancellationToken);
        }
    }
}
