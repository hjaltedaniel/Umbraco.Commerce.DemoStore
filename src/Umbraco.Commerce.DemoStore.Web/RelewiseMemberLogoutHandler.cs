using Relewise.Client.DataTypes;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Engage.Infrastructure.Analytics.Collection.Visitor;

namespace Umbraco.Commerce.DemoStore;

internal sealed class RelewiseMemberLogoutHandler(
    IHttpContextAccessor httpContextAccessor,
    IAnalyticsVisitorExternalIdHandler visitors) : INotificationAsyncHandler<MemberLogoutSuccessNotification>
{
    public Task HandleAsync(MemberLogoutSuccessNotification notification, CancellationToken cancellationToken)
    {
        if (httpContextAccessor.HttpContext is { Response.HasStarted: false } context &&
            StorefrontRelewiseUserLocator.TemporaryId(visitors.GetExternalId(context)) is not null)
        {
            // The previous visitor ID is linked to the signed-out member in Relewise.
            var id = visitors.CreateNewExternalId(context);
            visitors.SetExternalId(context, id);
            context.Items[StorefrontRelewiseUserLocator.CookieName] = User.ByTemporaryId(id.ToString("D"));
        }

        return Task.CompletedTask;
    }
}
