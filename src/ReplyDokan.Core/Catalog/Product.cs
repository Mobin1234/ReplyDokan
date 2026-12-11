using ReplyDokan.Core.Common;

namespace ReplyDokan.Core.Catalog;

/// <summary>Shop-er product. AI shudhu ekhane ja ache tai bolbe (dam/stock banabe na).</summary>
public class Product : ITenantOwned
{
    public int Id { get; set; }
    public Guid TenantId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Customer je naame dake: "kurti", "কুর্তি", "long kurti". AI matching-er jonno.</summary>
    public List<string> Aliases { get; set; } = [];

    /// <summary>Base dam (taka). Variant-e alada dam na thakle eta.</summary>
    public decimal Price { get; set; }

    /// <summary>Size/color variant (JSON column). Khali hole product-er variant nai.</summary>
    public List<ProductVariant> Variants { get; set; } = [];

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
}

public class ProductVariant
{
    /// <summary>"M", "L", "XL", "Red-L" ityadi.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Null hole product-er base dam.</summary>
    public decimal? Price { get; set; }

    public bool InStock { get; set; } = true;
}

public enum StockStatus
{
    InStock = 0,
    LowStock = 1,
    OutOfStock = 2,
}
