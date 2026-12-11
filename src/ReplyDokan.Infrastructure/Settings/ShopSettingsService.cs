using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Settings;
using ReplyDokan.Core.Tenants;
using ReplyDokan.Infrastructure.Catalog;
using ReplyDokan.Infrastructure.Persistence;

namespace ReplyDokan.Infrastructure.Settings;

public sealed class ShopSettingsService(IAppDbContextFactory dbFactory, ITenantContext tenant, TimeProvider clock)
{
    /// <summary>Current shop-er settings; ekhono save na hole default value (DB-te likhe na).</summary>
    public async Task<ShopSettings> GetAsync(CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        return await db.ShopSettings.AsNoTracking().FirstOrDefaultAsync(ct)
            ?? new ShopSettings { TenantId = tenant.TenantId ?? Guid.Empty };
    }

    public async Task<SaveResult> SaveAsync(ShopSettings input, CancellationToken ct = default)
    {
        var tenantId = tenant.TenantId ?? throw new InvalidOperationException("No shop (tenant) in the current context.");

        if (input.DeliveryChargeInsideDhaka < 0 || input.DeliveryChargeOutsideDhaka < 0)
            return SaveResult.Fail("Delivery charges can't be negative.");
        var template = (input.CommentReplyTemplate ?? string.Empty).Trim();
        if (template.Length == 0) return SaveResult.Fail("The comment reply template can't be empty.");
        if (template.Length > 500) return SaveResult.Fail("The comment reply template can't be longer than 500 characters.");

        await using var db = dbFactory.CreateDbContext();
        var entity = await db.ShopSettings.FirstOrDefaultAsync(ct);
        if (entity is null)
        {
            entity = new ShopSettings { TenantId = tenantId };
            db.ShopSettings.Add(entity);
        }

        entity.DeliveryChargeInsideDhaka = input.DeliveryChargeInsideDhaka;
        entity.DeliveryChargeOutsideDhaka = input.DeliveryChargeOutsideDhaka;
        entity.PaymentInfo = Clean(input.PaymentInfo);
        entity.ExtraFaq = Clean(input.ExtraFaq);
        entity.CommentReplyEnabled = input.CommentReplyEnabled;
        entity.CommentReplyTemplate = template;
        entity.UpdatedAt = clock.GetUtcNow();

        await db.SaveChangesAsync(ct);
        return SaveResult.Ok(0);
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
