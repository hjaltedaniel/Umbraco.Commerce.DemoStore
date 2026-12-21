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
    ILogger<EngageProfileSync> logger) :
    IEventHandler<AnalyticsPageviewExtractedEvent>,
    IEventHandler<ClientSideGoalCompletedEvent>,
    IEventHandler<PersonaScoredEvent>,
    IEventHandler<PersonaExplicitScoredEvent>,
    IEventHandler<PersonaExplicitScoreRemovedEvent>,
    IEventHandler<CustomerJourneyStepScoredEvent>,
    IEventHandler<CustomerJourneyStepExplicitScoredEvent>,
    IEventHandler<CustomerJourneyStepExplicitScoreRemovedEvent>
{
    public void Handle(AnalyticsPageviewExtractedEvent e) => Schedule(e.Pageview);
    public void Handle(ClientSideGoalCompletedEvent e) => Schedule(e.Pageview);
    public void Handle(PersonaScoredEvent e) => Schedule(e.VisitorId);
    public void Handle(PersonaExplicitScoredEvent e) => Schedule(e.VisitorId);
    public void Handle(PersonaExplicitScoreRemovedEvent e) => Schedule(e.VisitorId);
    public void Handle(CustomerJourneyStepScoredEvent e) => Schedule(e.VisitorId);
    public void Handle(CustomerJourneyStepExplicitScoredEvent e) => Schedule(e.VisitorId);
    public void Handle(CustomerJourneyStepExplicitScoreRemovedEvent e) => Schedule(e.VisitorId);

    private void Schedule(IPageview pageview)
    {
        if (pageview.Session?.Visitor is { VisitorType: VisitorType.Person } visitor)
        {
            Schedule(visitor.ExternalId, pageview);
        }
    }

    private void Schedule(Guid visitorId, IPageview? pageview = null)
    {
        if (accessor.HttpContext is not { } context ||
            StorefrontRelewiseUserLocator.TemporaryId(visitorId) is not { } temporaryId)
        {
            return;
        }

        // Several scores can change during one pageview. Read the final profile once Engage finishes.
        var key = (typeof(EngageProfileSync), visitorId);
        if (context.Items.TryAdd(key, pageview))
        {
            context.Response.OnCompleted(() => SyncAsync(context, visitorId, temporaryId, context.Items[key] as IPageview));
        }
        else if (pageview != null)
        {
            context.Items[key] = pageview;
        }
    }

    internal static bool CanSync(HttpContext context)
    {
        var services = context.RequestServices;
        return context.Response.StatusCode < 400 &&
            services.GetRequiredService<ModulePermissionsService>().GetPermissions(context).Personalization &&
            !services.GetRequiredService<IActiveSegmentService>().VisitorIsPreviewingSegment() &&
            !services.GetRequiredService<ISimulatedSegmentsService>().GetSimulatedSegmentIds().Any();
    }

    private async Task SyncAsync(HttpContext context, Guid visitorId, string temporaryId, IPageview? pageview)
    {
        try
        {
            var services = context.RequestServices;
            if (!CanSync(context))
            {
                return;
            }

            var user = StorefrontRelewiseUserLocator.ForVisitor(pageview?.UmbracoMemberKey, temporaryId);

            if (pageview != null)
            {
                var segments = services.GetRequiredService<ISegmentService>();
                var active = segments.GetActiveSegments(pageview).Select(s => s.Key).ToHashSet();
                foreach (var segment in segments.GetAll())
                {
                    user.Classifications![$"EngageSegment:{segment.Key:D}"] = active.Contains(segment.Key) ? segment.Name : null;
                }
            }

            var personas = services.GetRequiredService<IPersonaService>().GetPersonasForVisitor(visitorId);
            var steps = services.GetRequiredService<ICustomerJourneyService>().GetCustomerJourneyStepsForVisitor(visitorId);
            AddMemberships(user, "EngagePersona", personas.Select(x => (x.Key, x.Title)));
            AddMemberships(user, "EngageCustomerJourneyStep", steps.Select(x => (x.Key, x.Title)));

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            await services.GetRequiredService<ITracker>().TrackAsync(new UserUpdate(user), timeout.Token).WaitAsync(timeout.Token);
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
