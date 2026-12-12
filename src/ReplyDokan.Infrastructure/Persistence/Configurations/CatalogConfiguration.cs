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

        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.StockStatus).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Version).IsRowVersion();

        // List<string> -> JSON array (EF primitive collection).
        b.Property(x => x.Aliases).IsRequired();

        // Category muche gele product thakbe, shudhu category khali hobe.
        b.HasOne(x => x.Category)
            .WithMany()
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.SetNull);

        // ---- Tree in-memory: ProductNodes table theke load/save (ProductTreeStore) ----
        b.Ignore(x => x.RootNodeId);
        b.Ignore(x => x.Price);
        b.Ignore(x => x.StockQty);
        b.Ignore(x => x.Sku);
        b.Ignore(x => x.Details);
        b.Ignore(x => x.ChildLevel);
        b.Ignore(x => x.Children);
        b.Ignore(x => x.HasLegacyData);

        // ---- Purono column (ager format) — naam same, tai data thake; startup backfill row-e ane ----
        b.Property(x => x.LegacyPrice).HasColumnName("Price").HasPrecision(12, 2);
        b.Property(x => x.LegacyChildLevel).HasColumnName("ChildLevel").HasMaxLength(50);
        b.Property(x => x.LegacyChildren)
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                s => string.IsNullOrWhiteSpace(s) ? new List<ProductNode>() : JsonSerializer.Deserialize<List<ProductNode>>(s, JsonOptions) ?? new List<ProductNode>(),
                new ValueComparer<List<ProductNode>>(
                    (a, c) => JsonSerializer.Serialize(a, JsonOptions) == JsonSerializer.Serialize(c, JsonOptions),
                    v => JsonSerializer.Serialize(v, JsonOptions).GetHashCode(),
                    v => JsonSerializer.Deserialize<List<ProductNode>>(JsonSerializer.Serialize(v, JsonOptions), JsonOptions)!))
            .HasColumnName("Children")
            .HasColumnType("nvarchar(max)");

        b.OwnsMany(x => x.LegacyDetails, d =>
        {
            d.ToJson("Details");
            d.Property(p => p.Name).HasMaxLength(50);
            d.Property(p => p.Value).HasMaxLength(200);
        });

        b.OwnsMany(x => x.Options, o =>
        {
            o.ToJson("Options");
            o.Property(p => p.Name).HasMaxLength(50);
        });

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

/// <summary>
/// ProductNodes: adjacency list (ParentId) + materialized path. Root = ParentId NULL.
/// </summary>
public class CatalogNodeConfiguration : IEntityTypeConfiguration<CatalogNode>
{
    public void Configure(EntityTypeBuilder<CatalogNode> b)
    {
        b.ToTable("ProductNodes", t =>
        {
            t.HasCheckConstraint("CK_ProductNodes_Price", "[Price] IS NULL OR [Price] >= 0");
            t.HasCheckConstraint("CK_ProductNodes_StockQty", "[StockQty] IS NULL OR [StockQty] >= 0");
            t.HasCheckConstraint("CK_ProductNodes_Root", "([ParentId] IS NULL AND [Depth] = 0) OR ([ParentId] IS NOT NULL AND [Depth] > 0)");
        });

        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.LevelName).HasMaxLength(50);
        b.Property(x => x.Path).HasMaxLength(400).IsUnicode(false).IsRequired();
        b.Property(x => x.Price).HasPrecision(12, 2);
        b.Property(x => x.EffectivePrice).HasPrecision(12, 2);
        b.Property(x => x.Sku).HasMaxLength(50);
        b.Property(x => x.RowVersion).IsRowVersion();

        // Product muchle puro tree muche jay
        b.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // Self reference: child thakle parent DB-te shorasori muchbe na (service niche theke muche)
        b.HasOne(x => x.Parent)
            .WithMany()
            .HasForeignKey(x => x.ParentId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasMany(x => x.Attributes)
            .WithOne(a => a.Node)
            .HasForeignKey(a => a.NodeId)
            .OnDelete(DeleteBehavior.Cascade);

        // Editor: ek product-er puro tree ek query-te
        b.HasIndex(x => new { x.ProductId, x.ParentId, x.SortOrder });
        // Ek level-e ek naam ekbar (root bad: ParentId NULL filter-e bad pore)
        b.HasIndex(x => new { x.ParentId, x.Name }).IsUnique().HasFilter("[ParentId] IS NOT NULL");
        // Subtree: Path LIKE '/12/45/%'
        b.HasIndex(x => new { x.TenantId, x.Path });
        // Search/AI: bikri-joggo item, dam diye
        b.HasIndex(x => new { x.TenantId, x.IsLeaf, x.EffectivePrice });
    }
}

public class NodeAttributeConfiguration : IEntityTypeConfiguration<NodeAttribute>
{
    public void Configure(EntityTypeBuilder<NodeAttribute> b)
    {
        b.ToTable("NodeAttributes");
        b.HasKey(x => new { x.NodeId, x.Name });
        b.Property(x => x.Name).HasMaxLength(50).IsRequired();
        b.Property(x => x.Value).HasMaxLength(200).IsRequired();
        // Search: "Color = Red" je kono product-e
        b.HasIndex(x => new { x.TenantId, x.Name, x.Value });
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
