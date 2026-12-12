using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Core.Settings;

namespace ReplyDokan.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Bangla readable thakuk
    };

    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("Products", t =>
        {
            t.HasCheckConstraint("CK_Products_Price", "[Price] >= 0");
            // JSON column: nvarchar(max) + ISJSON (SQL Server 2016+ compatible).
            t.HasCheckConstraint("CK_Products_Aliases_IsJson", "ISJSON([Aliases]) = 1");
            t.HasCheckConstraint("CK_Products_Variants_IsJson", "[Variants] IS NULL OR ISJSON([Variants]) = 1");
            t.HasCheckConstraint("CK_Products_Options_IsJson", "[Options] IS NULL OR ISJSON([Options]) = 1");
            t.HasCheckConstraint("CK_Products_Details_IsJson", "[Details] IS NULL OR ISJSON([Details]) = 1");
            t.HasCheckConstraint("CK_Products_Children_IsJson", "[Children] IS NULL OR ISJSON([Children]) = 1");
        });

        // Seller-er level tree (Silk › Party › Red...) — je kono gobhirota, tai ekta JSON column-e
        // (EF owned type recursive hote pare na). Comparer JSON diye change dhore.
        b.Property(x => x.Children)
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                s => string.IsNullOrWhiteSpace(s) ? new List<ProductNode>() : JsonSerializer.Deserialize<List<ProductNode>>(s, JsonOptions) ?? new List<ProductNode>(),
                new ValueComparer<List<ProductNode>>(
                    (a, c) => JsonSerializer.Serialize(a, JsonOptions) == JsonSerializer.Serialize(c, JsonOptions),
                    v => JsonSerializer.Serialize(v, JsonOptions).GetHashCode(),
                    v => JsonSerializer.Deserialize<List<ProductNode>>(JsonSerializer.Serialize(v, JsonOptions), JsonOptions)!))
            .HasColumnName("Children")
            .HasColumnType("nvarchar(max)");
        b.Property(x => x.ChildLevel).HasMaxLength(50);

        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Price).HasPrecision(12, 2);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.StockStatus).HasConversion<string>().HasMaxLength(20);

        // List<string> -> JSON array (EF primitive collection).
        b.Property(x => x.Aliases).IsRequired();

        // Category muche gele product thakbe, shudhu category khali hobe.
        b.HasOne(x => x.Category)
            .WithMany()
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.SetNull);

        // Option (Color: [Red, Blue]) -> JSON column.
        b.OwnsMany(x => x.Options, o =>
        {
            o.ToJson("Options");
            o.Property(p => p.Name).HasMaxLength(50);
        });

        // Fixed detail (Fabric: Silk) -> JSON column.
        b.OwnsMany(x => x.Details, d =>
        {
            d.ToJson("Details");
            d.Property(p => p.Name).HasMaxLength(50);
            d.Property(p => p.Value).HasMaxLength(200);
        });

        // Variant (Red / M, dam, stock) -> JSON column, bhitore selection list.
        b.OwnsMany(x => x.Variants, v =>
        {
            v.ToJson("Variants");
            v.Property(p => p.Name).HasMaxLength(150);
            v.Property(p => p.Price).HasPrecision(12, 2);
            v.Property(p => p.Sku).HasMaxLength(50);
            v.OwnsMany(p => p.Selections);
        });

        // Ek shop-e ek naame ekta product (CSV import update-o ei naam diye).
        b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("Categories", t =>
            t.HasCheckConstraint("CK_Categories_Attributes_IsJson", "[Attributes] IS NULL OR ISJSON([Attributes]) = 1"));

        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();

        // Sub-category thakle parent delete hobe na (service age check kore, DB-o atkay).
        b.HasOne(x => x.Parent)
            .WithMany()
            .HasForeignKey(x => x.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

        b.OwnsMany(x => x.Attributes, a =>
        {
            a.ToJson("Attributes");
            a.Property(p => p.Name).HasMaxLength(50);
            a.Property(p => p.Kind).HasConversion<string>();
        });

        // Ek parent-er niche ek naame ekta category.
        b.HasIndex(x => new { x.TenantId, x.ParentId, x.Name }).IsUnique();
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
