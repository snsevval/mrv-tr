using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Controllers;
using MrvTr.Application.Common;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Services;

/// <summary>
/// Oturumdaki kullanıcıdan servis katmanının <see cref="Actor"/>'ünü üretir: kullanıcı, kurumu ve
/// (bayrak devleti hesabıysa) görebildiği bayraklar. Bayrak kapsamı kuralının tek yeri burasıdır.
/// </summary>
public sealed class ActorResolver(MrvTrDbContext db, UserManager<ApplicationUser> userManager)
{
    /// <summary>Oturumdaki kullanıcının Actor'ü; oturum ya da kurum yoksa null.</summary>
    public async Task<Actor?> FindAsync(ClaimsPrincipal principal)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null) return null;
        var org = await db.Organizations.FindAsync(user.OrganizationId);
        return org is null ? null : new Actor(user, org, await FlagScopeAsync(user, org));
    }

    /// <summary>Oturum yoksa 401, kullanıcının kurumu yoksa 403.</summary>
    public async Task<(Actor? actor, IActionResult? error)> ResolveAsync(ClaimsPrincipal principal, ControllerBase controller)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user is null) return (null, controller.Unauthorized());
        var org = await db.Organizations.FindAsync(user.OrganizationId);
        if (org is null) return (null, controller.Forbid());
        return (new Actor(user, org, await FlagScopeAsync(user, org)), null);
    }

    /// <summary>Bayrak devleti hesabı (ülkesi belli Yetkili İdare): yalnız kendi bayraklarındaki gemiler.
    /// Ülkesiz Yetkili İdare (idare) ve diğer kurumlar için null.</summary>
    private async Task<string[]?> FlagScopeAsync(ApplicationUser user, Organization org)
    {
        if (org.Type != OrganizationType.YetkiliIdare || string.IsNullOrWhiteSpace(org.Country)) return null;
        if (!org.IsApproved) return [];   // onaysız / askıdaki bayrak devleti hiçbir gemi görmez (H46)
        var claims = await userManager.GetClaimsAsync(user);
        return MrvTr.Application.Configuration.ConfigService.UserFlags(org.Country, claims.FirstOrDefault(c => c.Type == MrvTr.Application.Configuration.ConfigService.FlagsClaim)?.Value,
            claims.Any(c => c.Type == MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "createdBy"));
    }
}
