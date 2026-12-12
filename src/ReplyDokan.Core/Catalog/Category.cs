using ReplyDokan.Core.Common;

namespace ReplyDokan.Core.Catalog;

/// <summary>
/// Product category, tree hishebe: Saree &gt; Jamdani &gt; ... (ParentId).
/// Prottek category-te attribute template thake (Color: Red, Blue; Fabric: Silk...).
/// Sub-category parent-er template paye (inherit), nijer template diye override/jog korte pare.
/// </summary>
public class Category : ITenantOwned
{
    public const int MaxDepth = 4;

    public int Id { get; set; }
    public Guid TenantId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int? ParentId { get; set; }

    /// <summary>Navigation (notun parent-child ek shathe save korte, jemon CSV import).</summary>
    public Category? Parent { get; set; }

    public int SortOrder { get; set; }

    public List<AttributeTemplate> Attributes { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Category-r ekta attribute: naam, dhoron, ar suggested value.</summary>
public class AttributeTemplate
{
    public string Name { get; set; } = string.Empty;

    public AttributeKind Kind { get; set; } = AttributeKind.Option;

    /// <summary>Suggested value (product-e chhip hishebe ashe; seller bad/jog korte pare).</summary>
    public List<string> Values { get; set; } = [];
}

public enum AttributeKind
{
    /// <summary>Customer bachhe (Color, Size) — variant toiri hoy.</summary>
    Option = 0,

    /// <summary>Fixed tottho (Fabric, Length) — variant hoy na.</summary>
    Detail = 1,
}

/// <summary>Category list theke tree path o inherit kora template ber kora (DB chara, pure logic).</summary>
public static class CategoryTree
{
    /// <summary>Root theke ei category porjonto chain: [Saree, Jamdani]. Cycle thakle thame.</summary>
    public static List<Category> Chain(IReadOnlyDictionary<int, Category> byId, int categoryId)
    {
        var chain = new List<Category>();
        var seen = new HashSet<int>();
        int? current = categoryId;
        while (current is int id && byId.TryGetValue(id, out var c) && seen.Add(id))
        {
            chain.Insert(0, c);
            current = c.ParentId;
        }
        return chain;
    }

    public static string Path(IReadOnlyDictionary<int, Category> byId, int categoryId, string separator = " › ") =>
        string.Join(separator, Chain(byId, categoryId).Select(c => c.Name));

    /// <summary>
    /// Parent theke shuru kore shob template; ek naamer attribute child-e thakle child-er ta jitbe,
    /// kintu value list merge hoy (parent-er value + child-er notun value).
    /// </summary>
    public static List<AttributeTemplate> EffectiveAttributes(IReadOnlyDictionary<int, Category> byId, int categoryId)
    {
        var result = new List<AttributeTemplate>();
        foreach (var c in Chain(byId, categoryId))
        {
            foreach (var a in c.Attributes)
            {
                var existing = result.FirstOrDefault(x => string.Equals(x.Name, a.Name, StringComparison.OrdinalIgnoreCase));
                if (existing is null)
                {
                    result.Add(new AttributeTemplate { Name = a.Name, Kind = a.Kind, Values = [.. a.Values] });
                }
                else
                {
                    existing.Kind = a.Kind;
                    foreach (var v in a.Values.Where(v => !existing.Values.Contains(v, StringComparer.OrdinalIgnoreCase)))
                        existing.Values.Add(v);
                }
            }
        }
        return result;
    }

    /// <summary>Tree order-e (parent, tar child...) flat list, depth shoho — dropdown/list dekhanor jonno.</summary>
    public static List<(Category Category, int Depth)> Flatten(IEnumerable<Category> categories)
    {
        var all = categories.ToList();
        var ids = all.Select(c => c.Id).ToHashSet();
        var children = all
            .GroupBy(c => c.ParentId is int p && ids.Contains(p) ? p : (int?)null)
            .ToDictionary(g => g.Key ?? 0, g => g.OrderBy(c => c.SortOrder).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList());

        var result = new List<(Category, int)>();
        var visited = new HashSet<int>();
        void Walk(int parentKey, int depth)
        {
            if (!children.TryGetValue(parentKey, out var list)) return;
            foreach (var c in list)
            {
                if (!visited.Add(c.Id)) continue;
                result.Add((c, depth));
                Walk(c.Id, depth + 1);
            }
        }
        Walk(0, 0);
        return result;
    }
}
