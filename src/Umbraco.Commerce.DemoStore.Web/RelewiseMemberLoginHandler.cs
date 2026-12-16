using Relewise.Client;
using Relewise.Client.DataTypes;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Engage.Infrastructure.Analytics.Collection.Visitor;

namespace Umbraco.Commerce.DemoStore;

internal sealed class RelewiseMemberLoginHandler(
    IHttpContextAccessor httpContextAccessor,
    IAnalyticsVisitorExternalIdHandler visitors,
    ITracker tracker,
    ILogger<RelewiseMemberLoginHandler> logger) : INotificationAsyncHandler<MemberLoginSuccessNotification>
{
    public async Task HandleAsync(MemberLoginSuccessNotification notification, CancellationToken cancellationToken)
    {
        if (notification.MemberKey is not { } memberKey ||
            httpContextAccessor.HttpContext is not { } context ||
            context.Items.ContainsKey(typeof(StorefrontRelewiseUserLocator)))
        {
            return;
        }

        var authenticatedId = memberKey.ToString("D");
        context.Items[typeof(StorefrontRelewiseUserLocator)] = User.ByAuthenticatedId(authenticatedId);
        if (StorefrontRelewiseUserLocator.TemporaryId(visitors.GetExternalId(context)) is not { } temporaryId)
        {
            return;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            var user = User.ByAuthenticatedId(authenticatedId, temporaryId);
            await tracker.TrackAsync(new UserUpdate(user), timeout.Token).WaitAsync(timeout.Token);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not link the guest visitor to the signed-in member in Relewise.");
        }
    }
}
