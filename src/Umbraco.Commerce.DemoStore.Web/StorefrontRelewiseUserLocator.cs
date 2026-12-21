using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;
using Umbraco.Cms.Core.Security;
using Umbraco.Engage.Infrastructure.Analytics.Collection.Visitor;

namespace Umbraco.Commerce.DemoStore;

internal sealed class StorefrontRelewiseUserLocator(
    IHttpContextAccessor httpContextAccessor,
    IMemberManager memberManager,
    IAnalyticsVisitorExternalIdHandler? visitors = null) : IRelewiseUserLocator
{
    internal static string? TemporaryId(Guid? id) =>
        id is { } value && value != Guid.Empty && value != Engage.Data.Constants.Anonymization.AnonymousVisitorExternalId
            ? value.ToString("D")
            : null;

    internal static User ForVisitor(Guid? memberKey, string? temporaryId)
    {
        if (memberKey is { } key)
        {
            return temporaryId == null
                ? User.ByAuthenticatedId(key.ToString("D"))
                : User.ByAuthenticatedId(key.ToString("D"), temporaryId);
        }

        return temporaryId == null ? User.Anonymous() : User.ByTemporaryId(temporaryId);
    }

    internal const string CookieName = "DemoStore.RelewiseVisitor";

    internal static string CookiePath(HttpContext context) => context.Request.PathBase.Value is { Length: > 0 } path
        ? path
        : "/";

    public async Task<User> GetUserAsync()
    {
        if (httpContextAccessor.HttpContext is not { } context)
        {
            return User.Anonymous();
        }

        if (context.Items[CookieName] is User user)
        {
            return user;
        }

        var member = await memberManager.GetCurrentMemberAsync();
        if (visitors != null)
        {
            var visitorId = context.Response.HasStarted
                ? visitors.GetExternalId(context)
                : visitors.EnsureValidExternalId(context);
            return ForVisitor(member?.Key, TemporaryId(visitorId));
        }

        if (member != null)
        {
            user = User.ByAuthenticatedId(member.Key.ToString("D"));
            context.Items[CookieName] = user;
            return user;
        }

        if (!Guid.TryParseExact(context.Request.Cookies[CookieName], "N", out var id))
        {
            if (context.Response.HasStarted)
            {
                return User.Anonymous();
            }

            id = Guid.NewGuid();
            context.Response.Cookies.Append(CookieName, id.ToString("N"), new CookieOptions
            {
                HttpOnly = true,
                Secure = context.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                MaxAge = TimeSpan.FromDays(30),
                Path = CookiePath(context)
            });
        }

        user = User.ByTemporaryId(id.ToString("N"));
        context.Items[CookieName] = user;
        return user;
    }
}
