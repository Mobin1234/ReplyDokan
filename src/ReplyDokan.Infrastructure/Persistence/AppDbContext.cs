using System.Reflection;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Core.Common;
using ReplyDokan.Core.Settings;
using ReplyDokan.Core.Tenants;
using ReplyDokan.Core.Webhooks;
using ReplyDokan.Infrastructure.Identity;

namespace ReplyDokan.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenantContext)
    : IdentityDbContext<ApplicationUser>(options)
{
    public const string TenantFilter = "Tenant";

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<CatalogNode> ProductNodes => Set<CatalogNode>();
    public DbSet<NodeAttribute> NodeAttributes => Set<NodeAttribute>();
    public DbSet<ShopSettings> ShopSettings => Set<ShopSettings>();

    /// <summary>
    /// Query filter eta reference kore. EF prottek query-te ei context instance-er value parameter hishebe pathay,
    /// tai ek context-er filter arek context-e leak kore na.
    /// </summary>
    protected Guid? CurrentTenantId => tenantContext.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Persistence/Configurations folder-er shob IEntityTypeConfiguration nijei load hobe.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        ApplyTenantFilters(modelBuilder);
    }

    /// <summary>
    /// ITenantOwned shob entity-te: WHERE TenantId = @currentTenant.
    /// Tenant na thakle (null) kono row ashbe na. Admin/background kaje IgnoreQueryFilters([TenantFilter]) use korun.
    /// </summary>
    private void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        var method = typeof(AppDbContext).GetMethod(nameof(SetTenantFilter), BindingFlags.NonPublic | BindingFlags.Instance)!;

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (entityType.BaseType is null && typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType))
            {
                method.MakeGenericMethod(entityType.ClrType).Invoke(this, [modelBuilder]);
            }
        }
    }

    private void SetTenantFilter<T>(ModelBuilder modelBuilder) where T : class, ITenantOwned
    {
        modelBuilder.Entity<T>().HasQueryFilter(TenantFilter, e => e.TenantId == CurrentTenantId);
        modelBuilder.Entity<T>().HasIndex(e => e.TenantId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampTenant();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampTenant();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Notun tenant-owned row-e TenantId boshay; onno tenant-er row likhte dile exception.</summary>
    private void StampTenant()
    {
        var current = CurrentTenantId;

        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            switch (entry.State)
            {
                case EntityState.Added when entry.Entity.TenantId == Guid.Empty:
                    entry.Entity.TenantId = current
                        ?? throw new InvalidOperationException(
                            $"Saving {entry.Entity.GetType().Name} requires a tenant, but ITenantContext has none.");
                    break;

                case EntityState.Added or EntityState.Modified or EntityState.Deleted
                    when current is not null && entry.Entity.TenantId != current:
                    throw new InvalidOperationException(
                        $"Tenant {current} cannot modify {entry.Entity.GetType().Name} belonging to tenant {entry.Entity.TenantId}.");
            }
        }
    }
}
