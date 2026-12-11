using ReplyDokan.Core.Common;

namespace ReplyDokan.Core.Settings;

/// <summary>Shop-er niyom: AI reply-er context (delivery, payment, FAQ) ar comment template. Tenant prothi ekta row.</summary>
public class ShopSettings : ITenantOwned
{
    public const string DefaultCommentReplyTemplate = "Hi {name}, we've sent the details to your inbox. Please check 😊";

    /// <summary>Primary key-o eta (1 tenant = 1 settings row).</summary>
    public Guid TenantId { get; set; }

    public decimal DeliveryChargeInsideDhaka { get; set; } = 70;
    public decimal DeliveryChargeOutsideDhaka { get; set; } = 130;

    /// <summary>jemon: "bKash/Nagad 01XXXXXXXXX (personal). Cash on delivery available."</summary>
    public string? PaymentInfo { get; set; }

    /// <summary>Free-text FAQ: return policy, delivery time, exchange ityadi. AI context-e jay.</summary>
    public string? ExtraFaq { get; set; }

    public bool CommentReplyEnabled { get; set; } = true;

    /// <summary>Public comment reply. {name} = commenter-er naam.</summary>
    public string CommentReplyTemplate { get; set; } = DefaultCommentReplyTemplate;

    public DateTimeOffset UpdatedAt { get; set; }

    public string RenderCommentReply(string? commenterName) =>
        CommentReplyTemplate.Replace("{name}", string.IsNullOrWhiteSpace(commenterName) ? "there" : commenterName.Trim(),
            StringComparison.OrdinalIgnoreCase);
}
