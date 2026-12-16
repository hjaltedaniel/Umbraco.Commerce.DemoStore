using Relewise.Client.DataTypes;
using Relewise.Integrations.Umbraco;
using Umbraco.Cms.Core.Security;
using Umbraco.Engage.Infrastructure.Analytics.Collection.Visitor;

namespace Umbraco.Commerce.DemoStore;

internal sealed class StorefrontRelewiseUserLocator(
    IHttpContextAccessor httpContextAccessor,
    IMemberManager memberManager,
    IAnalyticsVisitorExternalIdHandler visitors) : IRelewiseUserLocator
{
    internal static string? TemporaryId(Guid? id) =>
        id is { } value && value != Guid.Empty && value != Engage.Data.Constants.Anonymization.AnonymousVisitorExternalId
            ? value.ToString("D")
            : null;

    public async Task<User> GetUserAsync()
    {
        if (httpContextAccessor.HttpContext is not { } context)
        {
            return User.Anonymous();
        }

        if (context.Items[typeof(StorefrontRelewiseUserLocator)] is User user)
        {
            return user;
        }

        if (await memberManager.GetCurrentMemberAsync() is { } member)
        {
            return User.ByAuthenticatedId(member.Key.ToString("D"));
        }

        var id = context.Response.HasStarted
            ? visitors.GetExternalId(context)
            : visitors.EnsureValidExternalId(context);
        return TemporaryId(id) is { } temporaryId ? User.ByTemporaryId(temporaryId) : User.Anonymous();
    }
}
