using System.Text;

namespace ReplyDokan.Core.Catalog;

/// <summary>
/// Product-er plain-text bornona — AI prompt-e ei text jabe (Phase 6),
/// ar editor-er "How the AI sees it" preview-teo eta dekhay.
///
/// Seller-er hierarchy hubhu tree hishebe: dam/attribute je level-e deya, sei level-er line-e dekhay
/// (niche-r level gulo ta inherit kore, nijer dam thakle override).
///   Saree
///   - Type: Silk — ৳100
///     - Color: Red
///   - Type: Cotton — price not listed
/// </summary>
public static class ProductDescriber
{
    public const int MaxLinesListed = 80;

    public static string Describe(Product p, string? categoryPath = null)
    {
        var sb = new StringBuilder();
        var root = ProductTree.RootOf(p);

        sb.Append(string.IsNullOrWhiteSpace(p.Name) ? "(product name)" : p.Name.Trim());
        if (!string.IsNullOrWhiteSpace(categoryPath)) sb.Append($" ({categoryPath})");
        // Product-er nijer dam thaklei header-e (shob item-er dam na hole range dekhabo na — bhul bujhabe)
        if (root.Price is decimal rootPrice)
            sb.Append($" — {ProductTree.Money(rootPrice)}").Append(p.Children.Count > 0 ? " (unless a type below says otherwise)" : "");
        else if (p.Children.Count == 0)
            sb.Append(" — price not listed");
        if (p.Children.Count == 0) AppendStock(sb, root);
        if (!p.IsActive) sb.Append(" [inactive: do not offer]");
        sb.AppendLine();

        if (p.Aliases.Count > 0)
            sb.AppendLine($"Also called: {string.Join(", ", p.Aliases)}");

        foreach (var d in Clean(p.Details))
            sb.AppendLine($"{d.Name}: {d.Value}");

        if (p.Children.Count > 0)
        {
            var levels = ProductTree.LevelNames(p).Select(l => string.Join("/", l));
            sb.AppendLine($"Customer chooses: {string.Join(" → ", levels)}");
            sb.AppendLine("A price or detail applies to everything nested under it, unless a deeper line gives its own.");

            var lines = 0;
            var total = ProductTree.CountNodes(p.Children);
            var path = new List<ProductPathStep> { new(null, root) };
            Walk(sb, p.ChildLevel, p.Children, depth: 0, path, ref lines);
            if (lines < total) sb.AppendLine($"... and {total - lines} more");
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

    private static void Walk(StringBuilder sb, string? level, List<ProductNode> nodes, int depth, List<ProductPathStep> path, ref int lines)
    {
        foreach (var n in nodes)
        {
            if (lines >= MaxLinesListed) return;
            lines++;
            path.Add(new ProductPathStep(level, n));

            sb.Append(new string(' ', depth * 2)).Append("- ");
            if (!string.IsNullOrWhiteSpace(level)) sb.Append(level.Trim()).Append(": ");
            sb.Append(n.Name.Trim());

            if (n.Price is decimal own)
                sb.Append(" — ").Append(ProductTree.Money(own));
            else if (n.Children.Count == 0 && ProductTree.EffectivePrice(path) is null)
                sb.Append(" — price not listed");

            AppendStock(sb, n);
            var attrs = Clean(n.Attributes).ToList();
            if (attrs.Count > 0) sb.Append(" [").Append(string.Join(", ", attrs.Select(a => $"{a.Name}: {a.Value}"))).Append(']');
            sb.AppendLine();

            if (n.Children.Count > 0) Walk(sb, n.ChildLevel, n.Children, depth + 1, path, ref lines);
            path.RemoveAt(path.Count - 1);
        }
    }

    private static void AppendStock(StringBuilder sb, ProductNode n)
    {
        if (!n.IsInStock) sb.Append(" (out of stock)");
        else if (n.StockQty is int qty) sb.Append($" ({qty} in stock)");
    }

    private static IEnumerable<ProductDetail> Clean(IEnumerable<ProductDetail> details) =>
        details.Where(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Value))
               .Select(d => new ProductDetail { Name = d.Name.Trim(), Value = d.Value.Trim() });
}
