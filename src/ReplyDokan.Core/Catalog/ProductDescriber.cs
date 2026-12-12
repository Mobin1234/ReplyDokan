using System.Globalization;
using System.Text;

namespace ReplyDokan.Core.Catalog;

/// <summary>
/// Product-er plain-text bornona — AI prompt-e ei text jabe (Phase 6),
/// ar editor-er "How the AI sees this product" preview-teo eta dekhay.
/// </summary>
public static class ProductDescriber
{
    public static string Describe(Product p, string? categoryPath = null)
    {
        var sb = new StringBuilder();
        sb.Append(p.Name);
        if (!string.IsNullOrWhiteSpace(categoryPath)) sb.Append($" ({categoryPath})");
        sb.Append($" — {Money(p.Price)}");
        if (!p.IsActive) sb.Append(" [inactive: do not offer]");
        sb.AppendLine();

        if (p.Aliases.Count > 0)
            sb.AppendLine($"Also called: {string.Join(", ", p.Aliases)}");

        foreach (var d in p.Details.Where(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Value)))
            sb.AppendLine($"{d.Name}: {d.Value}");

        foreach (var o in p.Options.Where(o => o.Values.Count > 0))
            sb.AppendLine($"{o.Name} options: {string.Join(", ", o.Values)}");

        var differentPrice = p.Variants.Where(v => v.Price is decimal vp && vp != p.Price).ToList();
        if (differentPrice.Count > 0)
            sb.AppendLine($"Price differs for: {string.Join(", ", differentPrice.Select(v => $"{v.Name} = {Money(v.Price!.Value)}"))}");

        var outOfStock = p.Variants.Where(v => !v.InStock).Select(v => v.Name).ToList();
        if (outOfStock.Count > 0)
            sb.AppendLine($"Out of stock: {string.Join(", ", outOfStock)}");

        sb.AppendLine(p.StockStatus switch
        {
            StockStatus.InStock => "Stock: available",
            StockStatus.LowStock => "Stock: only a few left",
            _ => "Stock: out of stock",
        });

        if (!string.IsNullOrWhiteSpace(p.Description))
            sb.AppendLine(p.Description.Trim());

        return sb.ToString().TrimEnd();
    }

    private static string Money(decimal amount) => "৳" + amount.ToString("#,0.##", CultureInfo.InvariantCulture);
}
