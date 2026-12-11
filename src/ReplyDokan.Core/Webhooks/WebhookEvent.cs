namespace ReplyDokan.Core.Webhooks;

/// <summary>
/// Meta (ba onno source) theke asha raw webhook payload. Webhook endpoint shudhu eta save kore
/// 200 OK dey; asol processing Hangfire job-e hoy (Phase 4). Debug o replay-er jonno rakha hoy.
/// </summary>
public class WebhookEvent
{
    public long Id { get; set; }

    /// <summary>"meta", "steadfast" ityadi.</summary>
    public string Source { get; set; } = "meta";

    /// <summary>Raw JSON body (nvarchar(max), ISJSON check constraint).</summary>
    public string Payload { get; set; } = "{}";

    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? ProcessedAt { get; set; }

    public string? Error { get; set; }
}
