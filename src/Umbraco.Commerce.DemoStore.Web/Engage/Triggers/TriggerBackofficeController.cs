using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Routing;
using Umbraco.Engage.Infrastructure.Profiles;

namespace Umbraco.Commerce.DemoStore;

[ApiController]
[Authorize(Policy = "BackOfficeAccess")]
[BackOfficeRoute("relewise-engage")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TriggerBackofficeController(IBackOfficeSecurityAccessor security) : ControllerBase
{
    private bool CanRead(string permission) =>
        security.BackOfficeSecurity?.CurrentUser?.Groups.Any(g => g.Permissions.Contains(permission)) == true;

    [HttpGet("categories")]
    public async Task<IActionResult> Categories(CancellationToken token)
    {
        var store = HttpContext.RequestServices.GetService<TriggerStore>();
        if (store == null) return NotFound();
        if (!CanRead("Engage.Personalization.Read")) return Forbid();
        return Ok(await store.CategoriesAsync(token));
    }

    [HttpGet("profiles/{id:long}")]
    public async Task<IActionResult> Profile(long id, CancellationToken token)
    {
        var store = HttpContext.RequestServices.GetService<TriggerStore>();
        if (store == null) return NotFound();
        if (!CanRead("Engage.Profiles.Read")) return Forbid();
        var profile = HttpContext.RequestServices.GetRequiredService<IProfileService>().GetProfile(id);
        if (profile == null) return NotFound();
        var categories = await store.CategoriesAsync(token);
        return Ok(store.Read(profile.VisitorExternalId).GroupBy(i => i.Category).Select(group => new
        {
            category = categories.GetValueOrDefault(group.Key) ?? group.Key.ToString(),
            occurrences = group.Count(),
            first = group.Last().ReceivedUtc,
            latest = group.First().ReceivedUtc,
            views = group.First().Views
        }));
    }
}
