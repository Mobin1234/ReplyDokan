using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReplyDokan.Core.Webhooks;

namespace ReplyDokan.Infrastructure.Persistence.Configurations;

public class WebhookEventConfiguration : IEntityTypeConfiguration<WebhookEvent>
{
    public void Configure(EntityTypeBuilder<WebhookEvent> b)
    {
        b.ToTable("WebhookEvents");
        b.HasKey(x => x.Id);

        b.Property(x => x.Source).HasMaxLength(32).IsRequired();

        // SQL Server 2025 native JSON type.
        b.Property(x => x.Payload).HasColumnType("json").IsRequired();

        b.Property(x => x.Error).HasMaxLength(4000);

        // Unprocessed event khujte (ProcessedAt IS NULL) dorkar hobe.
        b.HasIndex(x => x.ProcessedAt);
    }
}
