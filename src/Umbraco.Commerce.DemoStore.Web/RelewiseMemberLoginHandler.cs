using Relewise.Client;
using Relewise.Client.DataTypes;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Engage.Infrastructure.Analytics.Collection.Visitor;

namespace Umbraco.Commerce.DemoStore;

internal sealed class RelewiseMemberLoginHandler(
    IHttpContextAccessor httpContextAccessor,
    ITracker tracker,
    ILogger<RelewiseMemberLoginHandler> logger,
    IAnalyticsVisitorExternalIdHandler? visitors = null) : INotificationAsyncHandler<MemberLoginSuccessNotification>
{
    public async Task HandleAsync(MemberLoginSuccessNotification notification, CancellationToken cancellationToken)
    {
        if (notification.MemberKey is not { } memberKey ||
            httpContextAccessor.HttpContext is not { } context ||
            context.Items.ContainsKey(typeof(RelewiseMemberLoginHandler)))
        {
            return;
        }

        context.Items[typeof(RelewiseMemberLoginHandler)] = true;
        var authenticatedId = memberKey.ToString("D");
        var temporaryId = visitors != null
            ? StorefrontRelewiseUserLocator.TemporaryId(visitors.GetExternalId(context))
            : RetireGuestCookie(context);
        context.Items[StorefrontRelewiseUserLocator.CookieName] =
            StorefrontRelewiseUserLocator.ForVisitor(memberKey, visitors == null ? null : temporaryId);
        if (temporaryId == null)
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

    private static string? RetireGuestCookie(HttpContext context)
    {
        const string cookie = StorefrontRelewiseUserLocator.CookieName;
        if (context.Response.HasStarted || !Guid.TryParseExact(context.Request.Cookies[cookie], "N", out var id))
        {
            return null;
        }

        context.Response.Cookies.Delete(cookie, new CookieOptions
        {
            Path = StorefrontRelewiseUserLocator.CookiePath(context),
            Secure = context.Request.IsHttps,
            HttpOnly = true,
            SameSite = SameSiteMode.Lax
        });

        return id.ToString("N");
    }
}
