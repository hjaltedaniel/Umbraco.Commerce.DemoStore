using System.Text.Json;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Commerce.DemoStore.Models;

namespace Umbraco.Commerce.DemoStore;

public sealed class TastingFlightValidator : INotificationHandler<ContentSavingNotification>
{
    public void Handle(ContentSavingNotification notification)
    {
        foreach (var home in notification.SavedEntities.Where(x => x.ContentType.Alias == HomePage.ModelTypeAlias))
        {
            if (home.GetValue<string>("recommendations") is not { Length: > 0 } json) continue;
            foreach (var list in BlockValues(json, "notes"))
            {
                var notes = BlockValues(list, "note")
                    .SelectMany(value => JsonSerializer.Deserialize<string[]>(value) ?? []).ToArray();
                if (notes.Length is >= 2 and <= 5 && notes.Distinct().Count() == notes.Length &&
                    notes.All(TastingFlightProfiles.Profiles.ContainsKey)) continue;

                notification.CancelOperation(new EventMessage("Tasting Flight",
                    "Choose 2 to 5 different tasting notes in each flight.", EventMessageType.Error));
                return;
            }
        }
    }

    private static IEnumerable<string> BlockValues(string json, string alias)
    {
        using var document = JsonDocument.Parse(json);
        foreach (var block in document.RootElement.GetProperty("contentData").EnumerateArray())
        foreach (var property in block.GetProperty("values").EnumerateArray())
        {
            if (property.GetProperty("alias").GetString() == alias)
                yield return property.GetProperty("value").ToString();
        }
    }
}
