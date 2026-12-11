using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Core.Settings;

namespace ReplyDokan.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("Products", t =>
        {
            t.HasCheckConstraint("CK_Products_Price", "[Price] >= 0");
            // JSON column: nvarchar(max) + ISJSON (SQL Server 2016+ compatible).
            t.HasCheckConstraint("CK_Products_Aliases_IsJson", "ISJSON([Aliases]) = 1");
            t.HasCheckConstraint("CK_Products_Variants_IsJson", "[Variants] IS NULL OR ISJSON([Variants]) = 1");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Price).HasPrecision(12, 2);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.StockStatus).HasConversion<string>().HasMaxLength(20);

        // List<string> -> JSON array (EF primitive collection).
        b.Property(x => x.Aliases).IsRequired();

        // List<ProductVariant> -> ekta JSON column.
        b.OwnsMany(x => x.Variants, v =>
        {
            v.ToJson("Variants");
            v.Property(p => p.Name).HasMaxLength(50);
            v.Property(p => p.Price).HasPrecision(12, 2);
        });

        // Ek shop-e ek naame ekta product (CSV import update-o ei naam diye).
        b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}

public class ShopSettingsConfiguration : IEntityTypeConfiguration<ShopSettings>
{
    public void Configure(EntityTypeBuilder<ShopSettings> b)
    {
        b.ToTable("ShopSettings", t =>
        {
            t.HasCheckConstraint("CK_ShopSettings_Delivery", "[DeliveryChargeInsideDhaka] >= 0 AND [DeliveryChargeOutsideDhaka] >= 0");
        });

        b.HasKey(x => x.TenantId);
        b.Property(x => x.TenantId).ValueGeneratedNever();
        b.Property(x => x.DeliveryChargeInsideDhaka).HasPrecision(12, 2);
        b.Property(x => x.DeliveryChargeOutsideDhaka).HasPrecision(12, 2);
        b.Property(x => x.PaymentInfo).HasMaxLength(1000);
        b.Property(x => x.ExtraFaq).HasMaxLength(4000);
        b.Property(x => x.CommentReplyTemplate).HasMaxLength(500).IsRequired();
    }
}
