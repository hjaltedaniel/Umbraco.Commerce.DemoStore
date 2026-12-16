using Relewise.Client;
using Relewise.Client.DataTypes;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.Commerce.DemoStore;

internal sealed class RelewiseMemberLoginHandler(
    IHttpContextAccessor httpContextAccessor,
    ITracker tracker,
    ILogger<RelewiseMemberLoginHandler> logger) : INotificationAsyncHandler<MemberLoginSuccessNotification>
{
    public async Task HandleAsync(MemberLoginSuccessNotification notification, CancellationToken cancellationToken)
    {
        const string cookie = StorefrontRelewiseUserLocator.CookieName;
        if (notification.MemberKey is not { } memberKey ||
            httpContextAccessor.HttpContext is not { } context ||
            context.Response.HasStarted ||
            context.Items.ContainsKey(typeof(RelewiseMemberLoginHandler)) ||
            !Guid.TryParseExact(context.Request.Cookies[cookie], "N", out var temporaryId))
        {
            return;
        }

        var authenticatedId = memberKey.ToString("D");
        context.Items[typeof(RelewiseMemberLoginHandler)] = true;
        context.Items[cookie] = User.ByAuthenticatedId(authenticatedId);

        // Retire this guest ID so it cannot be linked to a different account on a shared browser.
        context.Response.Cookies.Delete(cookie, new CookieOptions
        {
            Path = StorefrontRelewiseUserLocator.CookiePath(context),
            Secure = context.Request.IsHttps,
            HttpOnly = true,
            SameSite = SameSiteMode.Lax
        });

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            var user = User.ByAuthenticatedId(authenticatedId, temporaryId.ToString("N"));
            await tracker.TrackAsync(new UserUpdate(user), timeout.Token).WaitAsync(timeout.Token);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not link the guest visitor to the signed-in member in Relewise.");
        }
    }
}
