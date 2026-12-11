namespace ReplyDokan.Core.Common;

/// <summary>
/// Je entity kono ekta shop (tenant)-er. AppDbContext eder upor nijei tenant query filter boshay,
/// ar notun row save korar shomoy TenantId nijei boshiye dey.
/// </summary>
public interface ITenantOwned
{
    Guid TenantId { get; set; }
}
