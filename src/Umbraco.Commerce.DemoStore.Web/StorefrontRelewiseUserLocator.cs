using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;

namespace Umbraco.Commerce.DemoStore;

internal sealed class StorefrontRelewiseUserLocator(IHttpContextAccessor httpContextAccessor) : IRelewiseUserLocator
{
    private const string CookieName = "DemoStore.RelewiseVisitor";

    public Task<User> GetUserAsync()
    {
        if (httpContextAccessor.HttpContext is not { } context)
        {
            return Task.FromResult(User.Anonymous());
        }

        if (context.Items[CookieName] is User user)
        {
            return Task.FromResult(user);
        }

        if (!Guid.TryParseExact(context.Request.Cookies[CookieName], "N", out var id))
        {
            if (context.Response.HasStarted)
            {
                return Task.FromResult(User.Anonymous());
            }

            id = Guid.NewGuid();
            context.Response.Cookies.Append(CookieName, id.ToString("N"), new CookieOptions
            {
                HttpOnly = true,
                Secure = context.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                MaxAge = TimeSpan.FromDays(30),
                Path = context.Request.PathBase.HasValue ? context.Request.PathBase.Value : "/"
            });
        }

        user = User.ByTemporaryId(id.ToString("N"));
        context.Items[CookieName] = user;
        return Task.FromResult(user);
    }
}
