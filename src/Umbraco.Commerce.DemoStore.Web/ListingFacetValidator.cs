using System.Text.Json;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;

namespace Umbraco.Commerce.DemoStore;

public sealed class ListingFacetValidator(IContentTypeService types) : INotificationHandler<ContentSavingNotification>
{
    public void Handle(ContentSavingNotification notification)
    {
        foreach (var page in notification.SavedEntities)
        {
            if (page.GetValue<string>("listingFacets") is not { Length: > 0 } json) continue;
            using var document = JsonDocument.Parse(json);
            var fields = new HashSet<string>();
            foreach (var block in document.RootElement.GetProperty("contentData").EnumerateArray())
            {
                var alias = types.Get(block.GetProperty("contentTypeKey").GetGuid())?.Alias;
                if (alias == null) continue;
                if (!fields.Add(alias is "listingPriceRanges" or "listingPriceSlider" ? "price" : alias))
                {
                    notification.CancelOperation(new EventMessage("Product listing",
                        "Use each filter only once. Choose either price ranges or a price slider.", EventMessageType.Error));
                    return;
                }
                foreach (var property in block.GetProperty("values").EnumerateArray())
                {
                    var value = property.GetProperty("value").ToString();
                    if (string.IsNullOrWhiteSpace(value)) continue;
                    var error = property.GetProperty("alias").GetString() switch
                    {
                        "priceBreaks" when PriceBand.FromBreaks(value).Length == 0 =>
                            "Enter increasing positive prices with up to two decimal places, e.g. 5, 12.50, 25.",
                        "sliderMaximum" when !int.TryParse(value, out var max) || max <= 0 =>
                            "Enter a positive whole number for the slider maximum.",
                        "visibleValues" when !int.TryParse(value, out var limit) || limit < 0 =>
                            "Enter zero or a positive whole number for initially visible values.",
                        _ => null
                    };
                    if (error == null) continue;
                    notification.CancelOperation(new EventMessage("Product listing", error, EventMessageType.Error));
                    return;
                }
            }
        }
    }
}
