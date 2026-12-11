namespace ReplyDokan.Core.Tenants;

/// <summary>
/// Ekhon kon shop-er hoye kaj hocche. Dashboard-e login kora user-er claim theke ashe;
/// background job-e (Phase 4) job nije set korbe.
/// TenantId null hole tenant-owned kono data dekha jabe na (safe default).
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }
}

/// <summary>Tenant chara context (design-time, health check, admin tool).</summary>
public sealed class NullTenantContext : ITenantContext
{
    public static readonly NullTenantContext Instance = new();

    public Guid? TenantId => null;
}

public static class TenantClaimTypes
{
    public const string TenantId = "rd_tenant_id";
}
