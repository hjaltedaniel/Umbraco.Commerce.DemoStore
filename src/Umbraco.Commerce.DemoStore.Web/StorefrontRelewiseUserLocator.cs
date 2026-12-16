using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;
using Umbraco.Cms.Core.Security;

namespace Umbraco.Commerce.DemoStore;

internal sealed class StorefrontRelewiseUserLocator(
    IHttpContextAccessor httpContextAccessor,
    IMemberManager memberManager) : IRelewiseUserLocator
{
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

        if (await memberManager.GetCurrentMemberAsync() is { } member)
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
