using ReplyDokan.Core.Common;

namespace ReplyDokan.Core.Catalog;

/// <summary>
/// DB row: product-er je kono level-er ekta item (table <c>ProductNodes</c>). Root ("Saree") = ParentId NULL, Depth 0.
/// Adjacency list (ParentId) + materialized path (Path) — je kono gobhirota, subtree ek query-te.
/// Editor/logic in-memory <see cref="ProductNode"/> tree use kore; ProductTreeStore duitar moddhe map kore.
/// </summary>
public class CatalogNode : ITenantOwned
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>NULL = root (1st level, product nije).</summary>
    public long? ParentId { get; set; }
    public CatalogNode? Parent { get; set; }

    /// <summary>Ei item kon level-er: "Fabric", "Style", "Color". Root-e NULL.</summary>
    public string? LevelName { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>0 = root, 1 = 2nd level ...</summary>
    public byte Depth { get; set; }

    /// <summary>Root theke id-er chain: "/12/45/78/". Subtree: Path LIKE '/12/45/%'.</summary>
    public string Path { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    /// <summary>NULL = upore-r level-er dam.</summary>
    public decimal? Price { get; set; }

    /// <summary>NULL = gona hoy na (shudhu IsAvailable). 0 = shesh.</summary>
    public int? StockQty { get; set; }

    public bool IsAvailable { get; set; } = true;

    public string? Sku { get; set; }

    /// <summary>Child nai = customer eta kene. Save-e maintain hoy.</summary>
    public bool IsLeaf { get; set; }

    /// <summary>Save-er shomoy hisab kora (nije ba upore-r) dam — search/AI-er jonno, read-e CTE lage na.</summary>
    public decimal? EffectivePrice { get; set; }

    /// <summary>Save-er shomoy hisab kora: ei item ar upore shob available, ar StockQty 0 na.</summary>
    public bool EffectiveAvailable { get; set; } = true;

    public List<NodeAttribute> Attributes { get; set; } = [];

    /// <summary>Optimistic concurrency (stock komano, ek shathe edit).</summary>
    public byte[]? RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Ekta level-er custom attribute (table <c>NodeAttributes</c>): Fabric = Silk, Weight = 500 g.</summary>
public class NodeAttribute : ITenantOwned
{
    public Guid TenantId { get; set; }

    public long NodeId { get; set; }
    public CatalogNode? Node { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;

    public int SortOrder { get; set; }
}
