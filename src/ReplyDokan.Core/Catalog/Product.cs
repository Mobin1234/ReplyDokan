using ReplyDokan.Core.Common;

namespace ReplyDokan.Core.Catalog;

/// <summary>
/// Shop-er product. AI shudhu ekhane ja ache tai bolbe (dam/stock banabe na).
///
/// Attribute model (seller nijer moto banate pare):
///   - <see cref="Options"/>: customer je gulo bachhe (Color, Size...). Option-er combination = <see cref="Variants"/>.
///   - <see cref="Details"/>: fixed tottho (Fabric: Silk, Length: 6 yards).
///   - <see cref="CategoryId"/>: category tree (Saree &gt; Jamdani); category-r attribute template theke editor pre-fill hoy.
/// </summary>
public class Product : ITenantOwned
{
    public const int MaxOptions = 3;
    public const int MaxVariants = 100;

    public int Id { get; set; }
    public Guid TenantId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>Customer je naame dake: "kurti", "কুর্তি", "long kurti". AI matching-er jonno.</summary>
    public List<string> Aliases { get; set; } = [];

    /// <summary>Base dam (taka). Variant-e alada dam na thakle eta.</summary>
    public decimal Price { get; set; }

    /// <summary>Customer-er bachai: Color [Red, Blue], Size [M, L]. Max <see cref="MaxOptions"/> ta.</summary>
    public List<ProductOption> Options { get; set; } = [];

    /// <summary>Option combination (Red / M ...), prottek-tar dam o stock. Option na thakle khali.</summary>
    public List<ProductVariant> Variants { get; set; } = [];

    /// <summary>Fixed tottho: Fabric: Silk, Length: 6 yards.</summary>
    public List<ProductDetail> Details { get; set; } = [];

    public StockStatus StockStatus { get; set; } = StockStatus.InStock;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Variant-er dam (override thakle), na hole base dam.</summary>
    public decimal PriceFor(string? variantName)
    {
        if (string.IsNullOrWhiteSpace(variantName)) return Price;
        var v = Variants.FirstOrDefault(x => string.Equals(x.Name, variantName.Trim(), StringComparison.OrdinalIgnoreCase));
        return v?.Price ?? Price;
    }

    /// <summary>
    /// Purono data (Phase 2-er prothom version): shudhu variant naam chilo, option chilo na.
    /// Oigulo ke "Size" option hishebe dhore notun format-e ane. Notun data-te kichu kore na.
    /// </summary>
    public void UpgradeLegacyVariants()
    {
        // DB-te column NULL ba purono JSON-e field na thakle EF list-e null boshay — khali list kore dao.
        Aliases ??= [];
        Options ??= [];
        Details ??= [];
        Variants ??= [];
        foreach (var o in Options) o.Values ??= [];
        foreach (var v in Variants) v.Selections ??= [];

        if (Options.Count > 0 || Variants.Count == 0) return;
        if (Variants.Any(v => v.Selections.Count > 0)) return;

        var option = new ProductOption { Name = "Size", Values = Variants.Select(v => v.Name).ToList() };
        Options.Add(option);
        foreach (var v in Variants)
            v.Selections = [new VariantSelection { Option = option.Name, Value = v.Name }];
    }
}

/// <summary>Customer-er bachai-er ekta group: Color -> [Red, Blue].</summary>
public class ProductOption
{
    public string Name { get; set; } = string.Empty;
    public List<string> Values { get; set; } = [];
}

/// <summary>Fixed attribute: Fabric = Silk.</summary>
public class ProductDetail
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public class ProductVariant
{
    /// <summary>Display naam: "Red / M". Option ekta hole shudhu value ("M").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Kon option-er kon value: [Color=Red, Size=M].</summary>
    public List<VariantSelection> Selections { get; set; } = [];

    /// <summary>Null hole product-er base dam.</summary>
    public decimal? Price { get; set; }

    public bool InStock { get; set; } = true;

    /// <summary>Seller-er nijer code (optional).</summary>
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
