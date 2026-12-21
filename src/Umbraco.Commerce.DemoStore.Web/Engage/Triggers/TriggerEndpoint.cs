using System.Security.Cryptography;
using System.Text;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.Commerce.DemoStore;

// Bind only the fields we use from Relewise's TriggerEndpointRequest. Never persist the envelope.
internal record TriggerDelivery(Guid DatasetId, Guid Id, string? TypeName, bool IsFakeTrigger,
    Dictionary<string, string>? Settings, TriggerResult? Trigger);
internal record TriggerResult(TriggerUser? User, CategoryInterest?[]? Categories);
internal record TriggerUser(string? TemporaryId, string[]? TemporaryIds);
internal record CategoryInterest(string[]? LastPath, int Views);

internal record CategoryInterestReceived(Guid ConfigurationId, Guid Visitor, Dictionary<Guid, int> Categories)
    : INotification
{
    public int Stored { get; set; }
}

internal static class TriggerEndpoint
{
    internal static async Task<IResult> Receive(TriggerDelivery delivery, HttpRequest request,
        IConfiguration configuration, IEventAggregator events, CancellationToken token)
    {
        var secret = configuration["EngageTriggers:Secret"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            return Results.NotFound();
        }

        var supplied = request.Headers["X-Engage-Secret"].FirstOrDefault()
            ?? delivery.Settings?.GetValueOrDefault("EngageSecret");
        if (supplied == null || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(secret)))
        {
            return Results.Unauthorized();
        }

        if (delivery.DatasetId == Guid.Empty || delivery.DatasetId != configuration.GetValue<Guid>("Relewise:DatasetId"))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        if (delivery.IsFakeTrigger && !configuration.GetValue<bool>("EngageTriggers:AllowTestDeliveries"))
        {
            return Results.Ok(new { ignored = "Test deliveries are disabled" });
        }

        if (delivery.TypeName?.Split('.').Last() is not ("ProductCategoryInterest" or "ProductCategoryInterestTriggerConfiguration"
            or "CategoryInterest" or "ProductCategoryInterestTrigger" or "ProductCategoryInterestTriggerResult"))
        {
            return Results.BadRequest("Unsupported trigger type.");
        }

        if (delivery.Id == Guid.Empty || delivery.Trigger?.User is not { } user ||
            delivery.Trigger.Categories is not { Length: > 0 } categories)
        {
            return Results.BadRequest("Expected a configuration ID, user and categories.");
        }

        // A member can have several devices. Never assign an event to all historical IDs.
        var id = user.TemporaryId ?? (user.TemporaryIds is [var only] ? only : null);
        if (!Guid.TryParse(id, out var visitor) || StorefrontRelewiseUserLocator.TemporaryId(visitor) == null)
        {
            return Results.Ok(new { ignored = "No unambiguous Engage visitor" });
        }

        var interests = new Dictionary<Guid, int>();
        foreach (var category in categories)
        {
            if (category?.LastPath is not { Length: > 0 } path || category.Views < 0 ||
                !Guid.TryParse(path[^1], out var key) || key == Guid.Empty)
            {
                return Results.BadRequest("Expected a category GUID at the end of each LastPath.");
            }
            interests[key] = Math.Max(category.Views, interests.GetValueOrDefault(key));
        }

        var notification = new CategoryInterestReceived(delivery.Id, visitor, interests);
        await events.PublishAsync(notification, token);
        return Results.Ok(new { stored = notification.Stored, skipped = interests.Count - notification.Stored });
    }
}
