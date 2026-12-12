using System.Globalization;

namespace ReplyDokan.Core.Catalog;

/// <summary>
/// Product-er bhitore je kono level-er ekta item: Saree › (Fabric) Silk › (Style) Party › (Color) Red.
/// Seller nije thik kore koto level, prottek level-er naam (<see cref="ChildLevel"/>), ar kon level-e dam/attribute.
/// Dam/attribute na dile upore-r level theke ashe (inherit).
/// </summary>
public class ProductNode
{
    /// <summary>UI-te select/edit-er jonno stable key (DB key na).</summary>
    public string Id { get; set; } = NewId();

    /// <summary>DB row id (<see cref="CatalogNode.Id"/>); 0 = notun, ekhono save hoy ni.</summary>
    public long NodeId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Null = upore-r level-er dam.</summary>
    public decimal? Price { get; set; }

    /// <summary>False hole ei item ar tar niche shob out of stock.</summary>
    public bool InStock { get; set; } = true;

    /// <summary>Koyta ache. Null = gona hoy na. 0 = shesh (out of stock).</summary>
    public int? StockQty { get; set; }

    /// <summary>Seller-er nijer code (optional).</summary>
    public string? Sku { get; set; }

    /// <summary>Available ar quantity (thakle) 0-er beshi.</summary>
    public bool IsInStock => InStock && (StockQty is null || StockQty > 0);

    /// <summary>Ei level-er attribute (Fabric: Silk, Weight: 500 g). Child override korte pare.</summary>
    public List<ProductDetail> Attributes { get; set; } = [];

    /// <summary>Niche-r level-er naam: "Style", "Color". Children na thakle null.</summary>
    public string? ChildLevel { get; set; }

    public List<ProductNode> Children { get; set; } = [];

    public static string NewId() => Guid.NewGuid().ToString("N")[..10];

    /// <summary>Notun id shoho gobhir copy (sibling-e structure copy korte).</summary>
    public ProductNode DeepClone() => new()
    {
        Name = Name,
        Price = Price,
        InStock = InStock,
        StockQty = StockQty,
        // SKU copy kori na: protteker alada hoy
        ChildLevel = ChildLevel,
        Attributes = Attributes.Select(a => new ProductDetail { Name = a.Name, Value = a.Value }).ToList(),
        Children = Children.Select(c => c.DeepClone()).ToList(),
    };
}

/// <summary>Root theke ekta item porjonto path (root = product nije).</summary>
public sealed record ProductPathStep(string? Level, ProductNode Node);

/// <summary>Ekta bikri-joggo item (shesh level), tar puro path o hisab kora dam/stock/attribute shoho.</summary>
public sealed record SellableItem(
    IReadOnlyList<ProductPathStep> Path,
    decimal? Price,
    bool InStock,
    IReadOnlyList<ProductDetail> Attributes)
{
    /// <summary>"Silk / Party / Red" (root bad). Root-i item hole khali.</summary>
    public string Name => string.Join(" / ", Path.Skip(1).Select(p => p.Node.Name));

    /// <summary>"Fabric: Silk · Style: Party · Color: Red"</summary>
    public string Choices => string.Join(" · ", Path.Skip(1).Select(p => $"{p.Level}: {p.Node.Name}"));

    /// <summary>Shesh level-er gona stock (null = gona hoy na).</summary>
    public int? StockQty => Path[^1].Node.StockQty;
}

/// <summary>Product tree-r upor hisab: shob item, dam inherit, level-er naam, validation.</summary>
public static class ProductTree
{
    public const int MaxDepth = 5;       // root-er niche koto level
    public const int MaxNodes = 500;
    public const int MaxNameLength = 100;
    public const int MaxLevelLength = 50;

    /// <summary>Product nije-i root node (naam, dam, attribute, prothom level-er naam, children).</summary>
    public static ProductNode RootOf(Product p) => new()
    {
        Id = "root",
        NodeId = p.RootNodeId,
        Name = p.Name,
        Price = p.Price,
        InStock = p.StockStatus != StockStatus.OutOfStock,
        StockQty = p.StockQty,
        Sku = p.Sku,
        Attributes = p.Details,
        ChildLevel = p.ChildLevel,
        Children = p.Children,
    };

    /// <summary>Shob bikri-joggo item: children nai emon node (root-er child na thakle root nije).</summary>
    public static List<SellableItem> Sellable(Product p)
    {
        var result = new List<SellableItem>();
        var root = RootOf(p);
        Walk(root, [new ProductPathStep(null, root)], result);
        return result;
    }

    private static void Walk(ProductNode node, List<ProductPathStep> path, List<SellableItem> result)
    {
        if (node.Children.Count == 0)
        {
            result.Add(new SellableItem(path.ToList(), EffectivePrice(path), path.All(s => s.Node.IsInStock), EffectiveAttributes(path)));
            return;
        }
        foreach (var child in node.Children)
        {
            path.Add(new ProductPathStep(node.ChildLevel, child));
            Walk(child, path, result);
            path.RemoveAt(path.Count - 1);
        }
    }

    /// <summary>Path-er shesh theke upore: prothom je dam paoa jay.</summary>
    public static decimal? EffectivePrice(IReadOnlyList<ProductPathStep> path)
    {
        for (var i = path.Count - 1; i >= 0; i--)
            if (path[i].Node.Price is decimal p) return p;
        return null;
    }

    /// <summary>Root theke niche: attribute merge (ek naam hole niche-r ta jete).</summary>
    public static List<ProductDetail> EffectiveAttributes(IReadOnlyList<ProductPathStep> path)
    {
        var result = new List<ProductDetail>();
        foreach (var step in path)
        {
            foreach (var a in step.Node.Attributes.Where(a => !string.IsNullOrWhiteSpace(a.Name) && !string.IsNullOrWhiteSpace(a.Value)))
            {
                result.RemoveAll(x => string.Equals(x.Name, a.Name, StringComparison.OrdinalIgnoreCase));
                result.Add(new ProductDetail { Name = a.Name.Trim(), Value = a.Value.Trim() });
            }
        }
        return result;
    }

    /// <summary>Level gulo, depth onujayi: [["Fabric"], ["Style", "Color"], ...] (branch onujayi naam alada hote pare).</summary>
    public static List<List<string>> LevelNames(Product p)
    {
        var levels = new List<List<string>>();
        void Visit(string? level, List<ProductNode> children, int depth)
        {
            if (children.Count == 0) return;
            while (levels.Count <= depth) levels.Add([]);
            if (!string.IsNullOrWhiteSpace(level) && !levels[depth].Contains(level, StringComparer.OrdinalIgnoreCase))
                levels[depth].Add(level.Trim());
            foreach (var c in children) Visit(c.ChildLevel, c.Children, depth + 1);
        }
        Visit(p.ChildLevel, p.Children, 0);
        return levels;
    }

    public static int CountNodes(IEnumerable<ProductNode> nodes) => nodes.Sum(n => 1 + CountNodes(n.Children));

    public static int Depth(IEnumerable<ProductNode> nodes) => nodes.Select(n => 1 + Depth(n.Children)).DefaultIfEmpty(0).Max();

    /// <summary>Root theke ei id-r node porjonto path (na pele null).</summary>
    public static List<ProductPathStep>? FindPath(Product p, string id)
    {
        var root = RootOf(p);
        if (id == root.Id) return [new ProductPathStep(null, root)];
        var path = new List<ProductPathStep> { new(null, root) };
        return Find(root, id, path) ? path : null;
    }

    private static bool Find(ProductNode node, string id, List<ProductPathStep> path)
    {
        foreach (var c in node.Children)
        {
            path.Add(new ProductPathStep(node.ChildLevel, c));
            if (c.Id == id || Find(c, id, path)) return true;
            path.RemoveAt(path.Count - 1);
        }
        return false;
    }

    public static (decimal? Min, decimal? Max) PriceRange(Product p)
    {
        var prices = Sellable(p).Where(s => s.Price is not null).Select(s => s.Price!.Value).ToList();
        return prices.Count == 0 ? (null, null) : (prices.Min(), prices.Max());
    }

    public static string FormatPriceRange(Product p)
    {
        var (min, max) = PriceRange(p);
        if (min is null) return "No price";
        return min == max ? Money(min.Value) : $"{Money(min.Value)} – {Money(max!.Value)}";
    }

    public static string Money(decimal amount) => "৳" + amount.ToString("#,0.##", CultureInfo.InvariantCulture);

    /// <summary>Save-er age porishkar: naam trim, khali attribute bad, child na thakle level-er naam null, id deya.</summary>
    public static void Normalize(List<ProductNode> nodes)
    {
        foreach (var n in nodes)
        {
            n.Name = (n.Name ?? string.Empty).Trim();
            n.Sku = string.IsNullOrWhiteSpace(n.Sku) ? null : n.Sku.Trim();
            if (string.IsNullOrWhiteSpace(n.Id)) n.Id = ProductNode.NewId();
            n.Attributes = (n.Attributes ?? [])
                .Where(a => !string.IsNullOrWhiteSpace(a.Name) && !string.IsNullOrWhiteSpace(a.Value))
                .Select(a => new ProductDetail { Name = a.Name.Trim(), Value = a.Value.Trim() })
                .ToList();
            n.Children ??= [];
            Normalize(n.Children);
            n.ChildLevel = n.Children.Count == 0 ? null : n.ChildLevel?.Trim();
        }
    }

    /// <summary>Tree-r bhul gulo (prothom ta ferot dey). Normalize-er por call korun.</summary>
    public static string? Validate(Product p)
    {
        if (CountNodes(p.Children) > MaxNodes) return $"A product can have at most {MaxNodes} items in total.";
        if (Depth(p.Children) > MaxDepth) return $"A product can go at most {MaxDepth} levels deep.";
        return ValidateChildren(p.Name, p.ChildLevel, p.Children);
    }

    private static string? ValidateChildren(string parentName, string? level, List<ProductNode> children)
    {
        if (children.Count == 0) return null;
        if (string.IsNullOrWhiteSpace(level))
            return $"Give the level under '{parentName}' a name (e.g. Color, Size, Type).";
        if (level.Length > MaxLevelLength) return $"Level name '{level[..20]}...' is too long (max {MaxLevelLength}).";

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in children)
        {
            if (c.Name.Length == 0) return $"Every {level} under '{parentName}' needs a name.";
            if (c.Name.Length > MaxNameLength) return $"'{c.Name[..20]}...' is too long (max {MaxNameLength} characters).";
            if (!seen.Add(c.Name)) return $"'{c.Name}' appears twice under '{parentName}'.";
            if (c.Price < 0) return $"Price of '{c.Name}' can't be negative.";
            if (c.StockQty < 0) return $"Stock quantity of '{c.Name}' can't be negative.";
            if (c.Sku?.Length > 50) return $"SKU of '{c.Name}' can't be longer than 50 characters.";
            if (c.Attributes.Any(a => a.Name.Length > 50 || a.Value.Length > 200))
                return $"An attribute on '{c.Name}' is too long (name max 50, value max 200).";
            var error = ValidateChildren(c.Name, c.ChildLevel, c.Children);
            if (error is not null) return error;
        }
        return null;
    }

    /// <summary>
    /// Purono format (Options + Variants matrix) theke tree: prothom option = prothom level, ...
    /// Variant-er dam/stock shesh level-er item-e boshe.
    /// </summary>
    public static (string? Level, List<ProductNode> Children) FromOptions(IReadOnlyList<ProductOption> options, IReadOnlyList<ProductVariant> variants)
    {
        var opts = VariantMatrix.Normalize(options);
        if (opts.Count == 0) return (null, []);

        List<ProductNode> Build(int index, List<VariantSelection> chosen)
        {
            var opt = opts[index];
            return opt.Values.Select(value =>
            {
                var sel = new List<VariantSelection>(chosen) { new() { Option = opt.Name, Value = value } };
                var node = new ProductNode { Name = value };
                if (index + 1 < opts.Count)
                {
                    node.ChildLevel = opts[index + 1].Name;
                    node.Children = Build(index + 1, sel);
                }
                else
                {
                    var v = variants.FirstOrDefault(x => x.Selections.Count == sel.Count && sel.All(s => x.Selections.Any(y =>
                        string.Equals(y.Option, s.Option, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(y.Value, s.Value, StringComparison.OrdinalIgnoreCase))));
                    node.Price = v?.Price;
                    node.InStock = v?.InStock ?? true;
                }
                return node;
            }).ToList();
        }

        return (opts[0].Name, Build(0, []));
    }
}
