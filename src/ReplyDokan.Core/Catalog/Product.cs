using ReplyDokan.Core.Common;

namespace ReplyDokan.Core.Catalog;

/// <summary>
/// Shop-er product. AI shudhu ekhane ja ache tai bolbe (dam/stock banabe na).
///
/// Structure puro seller-er hate (dekhun <see cref="ProductNode"/>):
///   Saree (৳500, Type: Silk saree)                         — ekhanei thamte pare, ba
///   Saree › [Fabric] Silk › [Style] Party › [Color] Red ৳5,000 — jotodur khushi.
///
/// Storage: <c>Products</c> row-e shudhu product-level tottho. Tree (root shoho) <c>ProductNodes</c> +
/// <c>NodeAttributes</c> table-e (<see cref="CatalogNode"/>). Load-er por niche-r in-memory property gulo
/// (<see cref="Price"/>, <see cref="Details"/>, <see cref="ChildLevel"/>, <see cref="Children"/>...) root node theke bhora hoy.
/// </summary>
public class Product : ITenantOwned
{
    public int Id { get; set; }
    public Guid TenantId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Purono category feature (UI theke bad). Data thakuk, pore lagle.</summary>
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>Customer je naame dake: "kurti", "কুর্তি", "long kurti". AI matching-er jonno.</summary>
    public List<string> Aliases { get; set; } = [];

    public StockStatus StockStatus { get; set; } = StockStatus.InStock;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Optimistic concurrency: editor khola obosthay onno keu save korle dhora pore.</summary>
    public byte[]? Version { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // ---- Tree (in-memory; DB-te ProductNodes) — root node-er value ----

    /// <summary>Root-er DB id (0 = ekhono save hoy ni).</summary>
    public long RootNodeId { get; set; }

    /// <summary>Root-er dam. Null hole niche-r level-e dam thakte hobe.</summary>
    public decimal? Price { get; set; }

    /// <summary>Root-er koyta stock (null = gona hoy na). Shudhu single-item product-e kaje lage.</summary>
    public int? StockQty { get; set; }

    public string? Sku { get; set; }

    /// <summary>Root-er attribute (Type: Silk saree...). Niche-r level inherit kore.</summary>
    public List<ProductDetail> Details { get; set; } = [];

    /// <summary>Prothom level-er naam ("Fabric", "Color"...). Children na thakle null.</summary>
    public string? ChildLevel { get; set; }

    /// <summary>Prothom level-er item (Silk, Katan...), protteker niche aro level thakte pare.</summary>
    public List<ProductNode> Children { get; set; } = [];

    // ---- Purono column (ProductNodes-er age). Startup backfill row-e niye khali kore. ----

    public decimal? LegacyPrice { get; set; }
    public List<ProductDetail> LegacyDetails { get; set; } = [];
    public string? LegacyChildLevel { get; set; }
    public List<ProductNode> LegacyChildren { get; set; } = [];

    /// <summary>[Legacy] Option list (aro purono format).</summary>
    public List<ProductOption> Options { get; set; } = [];

    /// <summary>[Legacy] Option combination (aro purono format).</summary>
    public List<ProductVariant> Variants { get; set; } = [];

    public bool HasLegacyData =>
        LegacyPrice is not null || (LegacyDetails?.Count ?? 0) > 0 || (LegacyChildren?.Count ?? 0) > 0
        || (Options?.Count ?? 0) > 0 || (Variants?.Count ?? 0) > 0;

    /// <summary>Purono column theke in-memory tree bhore (ProductNodes row na thakle).</summary>
    public void LoadFromLegacyColumns()
    {
        Price = LegacyPrice;
        Details = LegacyDetails ?? [];
        ChildLevel = LegacyChildLevel;
        Children = LegacyChildren ?? [];
        UpgradeToTree();
    }

    public void ClearLegacyColumns()
    {
        LegacyPrice = null;
        LegacyDetails = [];
        LegacyChildLevel = null;
        LegacyChildren = [];
        Options = [];
        Variants = [];
    }

    /// <summary>
    /// Item-er dam: "Silk / Party / Red" (puro path) ba shudhu shesh naam ("Red"); null/khali = product-er dam.
    /// Dam kothao na thakle null.
    /// </summary>
    public decimal? PriceFor(string? itemName)
    {
        if (string.IsNullOrWhiteSpace(itemName)) return Price;
        var name = itemName.Trim();
        var items = ProductTree.Sellable(this);
        var item = items.FirstOrDefault(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase))
                   ?? items.FirstOrDefault(i => string.Equals(i.Path[^1].Node.Name, name, StringComparison.OrdinalIgnoreCase));
        return item?.Price ?? Price;
    }

    /// <summary>
    /// Null list thik kore, ar <see cref="Options"/>/<see cref="Variants"/> (purono format, ba aro purono
    /// shudhu-size variant) theke tree banay. Tree age thekei thakle kichu kore na.
    /// </summary>
    public void UpgradeToTree()
    {
        Aliases ??= [];
        Options ??= [];
        Details ??= [];
        Variants ??= [];
        Children ??= [];
        foreach (var o in Options) o.Values ??= [];
        foreach (var v in Variants) v.Selections ??= [];
        FixNulls(Children);

        if (Children.Count > 0 || (Options.Count == 0 && Variants.Count == 0)) return;

        // Sobcheye purono: shudhu variant naam (M, L, XL) — "Size" option dhoro
        if (Options.Count == 0 && Variants.All(v => v.Selections.Count == 0))
        {
            Options = [new ProductOption { Name = "Size", Values = Variants.Select(v => v.Name).ToList() }];
            foreach (var v in Variants)
                v.Selections = [new VariantSelection { Option = "Size", Value = v.Name }];
        }

        var (level, children) = ProductTree.FromOptions(Options, Variants);
        ChildLevel = level;
        Children = children;
        Options = [];
        Variants = [];
    }

    private static void FixNulls(List<ProductNode> nodes)
    {
        foreach (var n in nodes)
        {
            n.Attributes ??= [];
            n.Children ??= [];
            if (string.IsNullOrWhiteSpace(n.Id)) n.Id = ProductNode.NewId();
            FixNulls(n.Children);
        }
    }
}

/// <summary>Attribute: Fabric = Silk.</summary>
public class ProductDetail
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

/// <summary>[Legacy] Customer-er bachai-er ekta group: Color -> [Red, Blue].</summary>
public class ProductOption
{
    public string Name { get; set; } = string.Empty;
    public List<string> Values { get; set; } = [];
}

/// <summary>[Legacy] Option combination. Notun data <see cref="ProductNode"/> use kore.</summary>
public class ProductVariant
{
    public string Name { get; set; } = string.Empty;
    public List<VariantSelection> Selections { get; set; } = [];
    public decimal? Price { get; set; }
    public bool InStock { get; set; } = true;
    public string? Sku { get; set; }
}

public class VariantSelection
{
    public string Option { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public enum StockStatus
{
    InStock = 0,
    LowStock = 1,
    OutOfStock = 2,
}
