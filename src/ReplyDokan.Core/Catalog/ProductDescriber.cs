using System.Text;

namespace ReplyDokan.Core.Catalog;

/// <summary>
/// Product-er plain-text bornona — AI prompt-e ei text jabe (Phase 6),
/// ar editor-er "How the AI sees this product" preview-teo eta dekhay.
/// </summary>
public static class ProductDescriber
{
    public const int MaxItemsListed = 60;

    public static string Describe(Product p, string? categoryPath = null)
    {
        var sb = new StringBuilder();
        var items = ProductTree.Sellable(p);

        sb.Append(string.IsNullOrWhiteSpace(p.Name) ? "(product name)" : p.Name.Trim());
        if (!string.IsNullOrWhiteSpace(categoryPath)) sb.Append($" ({categoryPath})");
        if (items.Count == 1 && items[0].Path.Count == 1)
        {
            sb.Append(items[0].Price is decimal single ? $" — {ProductTree.Money(single)}" : " — price not listed");
            if (p.StockQty is int rootQty) sb.Append($" ({rootQty} in stock)");
        }
        else if (ProductTree.PriceRange(p).Min is not null)
            sb.Append($" — {ProductTree.FormatPriceRange(p)}");
        if (!p.IsActive) sb.Append(" [inactive: do not offer]");
        sb.AppendLine();

        if (p.Aliases.Count > 0)
            sb.AppendLine($"Also called: {string.Join(", ", p.Aliases)}");

        foreach (var d in p.Details.Where(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Value)))
            sb.AppendLine($"{d.Name.Trim()}: {d.Value.Trim()}");

        if (p.Children.Count > 0)
        {
            var levels = ProductTree.LevelNames(p).Select(l => string.Join("/", l));
            sb.AppendLine($"Customer chooses: {string.Join(" → ", levels)}");
            foreach (var item in items.Take(MaxItemsListed))
            {
                sb.Append("- ").Append(item.Choices).Append(" — ");
                sb.Append(item.Price is decimal price ? ProductTree.Money(price) : "price not listed");
                if (!item.InStock) sb.Append(" (out of stock)");
                else if (item.StockQty is int qty) sb.Append($" ({qty} in stock)");
                // Root-er upore jog hoyeche emon attribute (level-e deya)
                var extra = item.Attributes.Where(a => !p.Details.Any(d =>
                    string.Equals(d.Name, a.Name, StringComparison.OrdinalIgnoreCase) && string.Equals(d.Value, a.Value, StringComparison.OrdinalIgnoreCase))).ToList();
                if (extra.Count > 0) sb.Append(" [").Append(string.Join(", ", extra.Select(a => $"{a.Name}: {a.Value}"))).Append(']');
                sb.AppendLine();
            }
            if (items.Count > MaxItemsListed)
                sb.AppendLine($"... and {items.Count - MaxItemsListed} more");
        }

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
}
