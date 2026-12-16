using Relewise.Client;
using Relewise.Client.DataTypes;
using Umbraco.Engage.Data.Analytics.Processed.Visitor;
using Umbraco.Engage.Infrastructure.Analytics.Processed;
using Umbraco.Engage.Infrastructure.Events;
using Umbraco.Engage.Infrastructure.Permissions.ModulePermissions;
using Umbraco.Engage.Infrastructure.Personalization.Segments;
using Umbraco.Engage.Infrastructure.Personalization.Segments.SimulatedSegments;
using Umbraco.Engage.Infrastructure.Personalization.Services;

namespace Umbraco.Commerce.DemoStore;

internal sealed class EngageProfileSync(
    IHttpContextAccessor accessor,
    ILogger<EngageProfileSync> logger) : IEventHandler<AnalyticsPageviewExtractedEvent>
{
    public void Handle(AnalyticsPageviewExtractedEvent notification)
    {
        if (accessor.HttpContext is { } context && HttpMethods.IsGet(context.Request.Method))
        {
            context.Response.OnCompleted(() => SyncAsync(context, notification.Pageview));
        }
    }

    private async Task SyncAsync(HttpContext context, IPageview pageview)
    {
        try
        {
            var services = context.RequestServices;
            if (context.Response.StatusCode != StatusCodes.Status200OK ||
                context.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) != true ||
                pageview.Session.Visitor is not { VisitorType: VisitorType.Person } visitor ||
                StorefrontRelewiseUserLocator.TemporaryId(visitor.ExternalId) is not { } temporaryId ||
                !services.GetRequiredService<ModulePermissionsService>().GetPermissions(context).Personalization ||
                services.GetRequiredService<IActiveSegmentService>().VisitorIsPreviewingSegment() ||
                services.GetRequiredService<ISimulatedSegmentsService>().GetSimulatedSegmentIds().Any())
            {
                return;
            }

            var user = pageview.UmbracoMemberKey is { } memberKey
                ? User.ByAuthenticatedId(memberKey.ToString("D"))
                : User.ByTemporaryId(temporaryId);
            var personas = services.GetRequiredService<IPersonaService>().GetPersonasForVisitor(visitor.ExternalId);
            var steps = services.GetRequiredService<ICustomerJourneyService>().GetCustomerJourneyStepsForVisitor(visitor.ExternalId);

            AddMemberships(user, "EngageSegment",
                (pageview.PageviewSegments ?? []).Select(x => (x.Segment.Key, (string?)x.Segment.Name)));
            AddMemberships(user, "EngagePersona", personas.Select(x => (x.Key, x.Title)));
            AddMemberships(user, "EngageCustomerJourneyStep", steps.Select(x => (x.Key, x.Title)));

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            await services.GetRequiredService<ITracker>().TrackAsync(new UserUpdate(user), timeout.Token);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not sync the Engage visitor profile to Relewise.");
        }
    }

    private static void AddMemberships(User user, string key, IEnumerable<(Guid Id, string? Name)> memberships)
    {
        var items = memberships.OrderBy(x => x.Id).ToList();
        user.Data![key + "s"] = new DataValue(items.Select(x => x.Name ?? x.Id.ToString("D")).ToList());
        user.Data[key + "Ids"] = new DataValue(items.Select(x => x.Id.ToString("D")).ToList());
    }
}
