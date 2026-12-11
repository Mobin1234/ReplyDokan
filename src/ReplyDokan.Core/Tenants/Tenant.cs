namespace ReplyDokan.Core.Tenants;

/// <summary>Ekta shop = ekta tenant.</summary>
public class Tenant
{
    public Guid Id { get; set; }

    public string ShopName { get; set; } = string.Empty;

    /// <summary>Phase 10-e Plan table ashle FK hobe. Trial-e null.</summary>
    public int? PlanId { get; set; }

    public TenantStatus Status { get; set; } = TenantStatus.Trial;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset TrialEndsAt { get; set; }

    public bool IsTrialActive(DateTimeOffset now) => Status == TenantStatus.Trial && now < TrialEndsAt;

    public int TrialDaysLeft(DateTimeOffset now) =>
        Math.Max(0, (int)Math.Ceiling((TrialEndsAt - now).TotalDays));
}

public enum TenantStatus
{
    Trial = 0,
    Active = 1,
    Suspended = 2,
}
