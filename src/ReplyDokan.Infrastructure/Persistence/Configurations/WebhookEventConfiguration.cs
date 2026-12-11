using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReplyDokan.Core.Webhooks;

namespace ReplyDokan.Infrastructure.Persistence.Configurations;

public class WebhookEventConfiguration : IEntityTypeConfiguration<WebhookEvent>
{
    public void Configure(EntityTypeBuilder<WebhookEvent> b)
    {
        // JSON: nvarchar(max) + ISJSON check. SQL Server 2016+ (LocalDB 2019 shoho) shob version-e chole;
        // invalid JSON DB nijei reject kore. (Native `json` type shudhu SQL Server 2025-e.)
        b.ToTable("WebhookEvents", t =>
            t.HasCheckConstraint("CK_WebhookEvents_Payload_IsJson", "ISJSON([Payload]) = 1"));

        b.HasKey(x => x.Id);

        b.Property(x => x.Source).HasMaxLength(32).IsRequired();
        b.Property(x => x.Payload).IsRequired(); // string -> nvarchar(max)
        b.Property(x => x.Error).HasMaxLength(4000);

        // Unprocessed event khujte (ProcessedAt IS NULL) dorkar hobe.
        b.HasIndex(x => x.ProcessedAt);
    }
}
