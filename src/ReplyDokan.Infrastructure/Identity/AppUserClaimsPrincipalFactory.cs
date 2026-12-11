using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using ReplyDokan.Core.Tenants;

namespace ReplyDokan.Infrastructure.Identity;

/// <summary>Login cookie-te tenant id claim jog kore, jate ITenantContext prottek request-e DB chara jante pare.</summary>
public sealed class AppUserClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser>(userManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (user.TenantId is Guid tenantId)
        {
            identity.AddClaim(new Claim(TenantClaimTypes.TenantId, tenantId.ToString()));
        }
        return identity;
    }
}
