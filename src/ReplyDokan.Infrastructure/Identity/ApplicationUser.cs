using Microsoft.AspNetCore.Identity;
using ReplyDokan.Core.Tenants;

namespace ReplyDokan.Infrastructure.Identity;

/// <summary>
/// Login user. MVP-te 1 tenant-e 1 user. TenantId null shudhu platform admin-er jonno (Phase 10).
/// </summary>
public class ApplicationUser : IdentityUser
{
    public Guid? TenantId { get; set; }

    public Tenant? Tenant { get; set; }
}
