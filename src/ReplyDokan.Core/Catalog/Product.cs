using ReplyDokan.Core.Common;

namespace ReplyDokan.Core.Catalog;

/// <summary>
/// Shop-er product. AI shudhu ekhane ja ache tai bolbe (dam/stock banabe na).
///
/// Structure puro seller-er hate (dekhun <see cref="ProductNode"/>):
///   Saree (৳500, Type: Silk saree)                         — ekhanei thamte pare, ba
///   Saree › [Fabric] Silk › [Style] Party › [Color] Red ৳5,000 — jotodur khushi.
/// Product nije root: <see cref="Price"/>, <see cref="Details"/> (attribute), <see cref="ChildLevel"/>, <see cref="Children"/>.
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

    /// <summary>Root-er dam. Null hole niche-r level-e dam thakte hobe.</summary>
    public decimal? Price { get; set; }

    /// <summary>Root-er attribute (Type: Silk saree, Fabric: Cotton...). Niche-r level inherit kore.</summary>
    public List<ProductDetail> Details { get; set; } = [];

    /// <summary>Prothom level-er naam ("Fabric", "Color"...). Children na thakle null.</summary>
    public string? ChildLevel { get; set; }

    /// <summary>Prothom level-er item (Silk, Katan...), protteker niche aro level thakte pare.</summary>
    public List<ProductNode> Children { get; set; } = [];

    public StockStatus StockStatus { get; set; } = StockStatus.InStock;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // ---- Purono format (shudhu porar jonno; load-e tree-te convert hoy, save-e khali hoy) ----

    /// <summary>[Legacy] Option list. <see cref="UpgradeToTree"/> eta <see cref="Children"/>-e ane.</summary>
    public List<ProductOption> Options { get; set; } = [];

    /// <summary>[Legacy] Option combination. <see cref="UpgradeToTree"/> eta <see cref="Children"/>-e ane.</summary>
    public List<ProductVariant> Variants { get; set; } = [];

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
    /// DB theke load-er por call korun: null list thik kore, ar purono Options/Variants (ba aro purono
    /// shudhu-size variant) theke tree banay. Notun format-e thakle kichu kore na.
    /// </summary>
    public void UpgradeToTree()
    {
        // DB-te column NULL ba purono JSON-e field na thakle EF list-e null boshay — khali list kore dao.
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
