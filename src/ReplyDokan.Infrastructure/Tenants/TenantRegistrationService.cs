using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Tenants;
using ReplyDokan.Infrastructure.Identity;
using ReplyDokan.Infrastructure.Persistence;

namespace ReplyDokan.Infrastructure.Tenants;

public sealed record TenantRegistrationResult(
    bool Succeeded,
    Tenant? Tenant,
    ApplicationUser? User,
    IReadOnlyList<IdentityError> Errors)
{
    public static TenantRegistrationResult Success(Tenant tenant, ApplicationUser user) => new(true, tenant, user, []);
    public static TenantRegistrationResult Failed(IEnumerable<IdentityError> errors) => new(false, null, null, errors.ToList());
}

/// <summary>Signup: notun shop (Tenant, 14 din trial) + tar user ekshathe toiri kore.</summary>
public sealed class TenantRegistrationService(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    TimeProvider clock)
{
    public const int TrialDays = 14;

    public async Task<TenantRegistrationResult> RegisterAsync(string shopName, string email, string password)
    {
        var now = clock.GetUtcNow();
        var tenant = new Tenant
        {
            Id = Guid.CreateVersion7(),
            ShopName = shopName.Trim(),
            Status = TenantStatus.Trial,
            CreatedAt = now,
            TrialEndsAt = now.AddDays(TrialDays),
        };

        var user = new ApplicationUser
        {
            UserName = email.Trim(),
            Email = email.Trim(),
            TenantId = tenant.Id,
            Tenant = tenant,
        };

        // UserStore ar ei service ekoi scoped AppDbContext use kore. Tai CreateAsync-er bhitorer
        // ekta SaveChanges-e Tenant o User duitai ek shathe (atomic) insert hoy — alada transaction lage na.
        db.Tenants.Add(tenant);
        var result = await userManager.CreateAsync(user, password);

        if (!result.Succeeded)
        {
            // Validation fail (dupe email, durbol password): tenant DB-te jay ni, tracker theke shoriye dao.
            db.Entry(tenant).State = EntityState.Detached;
            return TenantRegistrationResult.Failed(result.Errors);
        }

        return TenantRegistrationResult.Success(tenant, user);
    }
}
