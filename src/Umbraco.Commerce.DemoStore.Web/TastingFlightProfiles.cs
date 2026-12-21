using Umbraco.Commerce.DemoStore.Models;
using Umbraco.Extensions;

namespace Umbraco.Commerce.DemoStore;

public static class TastingFlightProfiles
{
    // Each flavour keeps its own cup and fallback tea when editors reorder a flight.
    public static readonly IReadOnlyDictionary<string, (string Cup, Guid FallbackProduct)> Profiles =
        new Dictionary<string, (string, Guid)>
        {
            ["Floral"] = ("floral", new("7a225991-4775-4ad0-98cc-a327d0df95b3")),
            ["Fruity & Citrus"] = ("citrus", new("6f693a01-078b-40fd-b725-3d3debed6694")),
            ["Vegetal & Marine"] = ("vegetal", new("092b55e4-c98f-4fec-bd84-4aae2fd9c7cb")),
            ["Malty & Toasty"] = ("malty", new("2fa949e4-2acb-4aef-bb7c-4d3a5f7bbe52")),
            ["Woody & Earthy"] = ("woody", new("d173ffe1-c8a4-4f0f-83fe-6c67672aaeb5")),
            ["Spicy & Sweet"] = ("spicy", new("5100614f-4a2a-46aa-9c6f-d16ef558238a")),
            ["Smoky"] = ("smoky", new("3cf1978e-fc54-4286-a337-7aab4e9ee225"))
        };

    public static bool CanServe(ProductPage tea, string note) =>
        tea.TastingNotes?.Contains(note) == true && tea.GetPrimaryImage() != null &&
        (TeaNotes.Get(tea.Sku) != null || !string.IsNullOrWhiteSpace(tea.ShortDescription)) &&
        (tea.Sku != "GP020" || note != "Fruity & Citrus") &&
        (tea.Sku != "NM001" || note == "Spicy & Sweet") &&
        tea.Children<ProductVariant>().Any(pack => ProductListingViewComponent.PackFormat(pack.Name) != null);

    public static bool HasFlight(this HomePage home) =>
        home.Recommendations?.Any(block => block.Content is TastingFlight) == true;
}
