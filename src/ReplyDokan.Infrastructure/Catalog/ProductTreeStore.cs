using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Infrastructure.Persistence;

namespace ReplyDokan.Infrastructure.Catalog;

/// <summary>
/// ProductNodes/NodeAttributes row ⇄ in-memory <see cref="ProductNode"/> tree.
/// Load: ek query-te product-er shob row, tarpor memory-te tree.
/// Save: <see cref="ProductTreeWriter"/> (3 dhap, ek transaction-e).
/// </summary>
public static class ProductTreeStore
{
    /// <summary>Product gulor shob node (attribute shoho), ProductId onujayi group.</summary>
    public static async Task<Dictionary<int, List<CatalogNode>>> LoadAsync(
        AppDbContext db, IReadOnlyCollection<int> productIds, bool track, CancellationToken ct)
    {
        if (productIds.Count == 0) return [];
        var ids = productIds.ToList();
        var query = db.ProductNodes.Include(n => n.Attributes).Where(n => ids.Contains(n.ProductId));
        if (!track) query = query.AsNoTracking();
        var rows = await query.ToListAsync(ct);
        return rows.GroupBy(r => r.ProductId).ToDictionary(g => g.Key, g => g.ToList());
    }

    /// <summary>Row theke product-er in-memory tree (Price, Details, ChildLevel, Children...).</summary>
    public static void Hydrate(Product p, IReadOnlyList<CatalogNode>? rows)
    {
        var root = rows?.FirstOrDefault(r => r.ParentId is null);
        if (root is null)
        {
            // ProductNodes-e row nai: purono column (backfill-er age) theke
            if (p.HasLegacyData) p.LoadFromLegacyColumns();
            else p.UpgradeToTree();
            return;
        }

        var byParent = rows!.Where(r => r.ParentId is not null)
            .GroupBy(r => r.ParentId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.SortOrder).ThenBy(r => r.Id).ToList());

        List<ProductNode> Build(long parentId) =>
            byParent.TryGetValue(parentId, out var kids)
                ? kids.Select(r =>
                {
                    var children = Build(r.Id);
                    return new ProductNode
                    {
                        Id = "n" + r.Id,
                        NodeId = r.Id,
                        Name = r.Name,
                        Price = r.Price,
                        InStock = r.IsAvailable,
                        StockQty = r.StockQty,
                        Sku = r.Sku,
                        Attributes = ToDetails(r.Attributes),
                        Children = children,
                        ChildLevel = children.Count > 0 ? byParent[r.Id][0].LevelName : null,
                    };
                }).ToList()
                : [];

        p.RootNodeId = root.Id;
        p.Price = root.Price;
        p.StockQty = root.StockQty;
        p.Sku = root.Sku;
        p.Details = ToDetails(root.Attributes);
        p.Children = Build(root.Id);
        p.ChildLevel = p.Children.Count > 0 ? byParent[root.Id][0].LevelName : null;
        p.UpgradeToTree(); // null-safety
    }

    private static List<ProductDetail> ToDetails(IEnumerable<NodeAttribute> attrs) =>
        attrs.OrderBy(a => a.SortOrder).Select(a => new ProductDetail { Name = a.Name, Value = a.Value }).ToList();

    /// <summary>
    /// Tree save, 3 dhape (ek transaction-e): 1) muche-fela row delete, 2) update + insert (naam temp —
    /// "A↔B" swap-e unique index na bhangar jonno), 3) asol naam + Path (id lage). Relational DB-te transaction.
    /// </summary>
    public static async Task SaveAsync(AppDbContext db, IReadOnlyList<ProductTreeWriter> writers, CancellationToken ct)
    {
        async Task Run()
        {
            foreach (var w in writers) w.DeleteRemoved();
            await db.SaveChangesAsync(ct);
            foreach (var w in writers) w.Upsert();
            await db.SaveChangesAsync(ct);
            foreach (var w in writers) w.FinalizeNamesAndPaths();
            await db.SaveChangesAsync(ct);
        }

        if (!db.Database.IsRelational())
        {
            await Run();
            return;
        }

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await Run();
            await tx.CommitAsync(ct);
        });
    }
}

/// <summary>Ek product-er in-memory tree ke tracked row-e sync kore (ProductTreeStore.SaveAsync chalay).</summary>
public sealed class ProductTreeWriter(AppDbContext db, Product entity, Product input, List<CatalogNode> existing, DateTimeOffset now)
{
    private readonly Dictionary<long, CatalogNode> _existingById = existing.ToDictionary(r => r.Id);
    private readonly List<(CatalogNode Row, string FinalName, CatalogNode? Parent)> _written = [];

    /// <summary>Dhap 1: input-e nai emon row muche (attribute DB cascade-e jay).</summary>
    public void DeleteRemoved()
    {
        var keep = new HashSet<long>();
        void Collect(IEnumerable<ProductNode> nodes)
        {
            foreach (var n in nodes)
            {
                if (n.NodeId > 0) keep.Add(n.NodeId);
                Collect(n.Children);
            }
        }
        Collect(input.Children);
        var root = existing.FirstOrDefault(r => r.ParentId is null);
        if (root is not null) keep.Add(root.Id);

        foreach (var row in existing.Where(r => !keep.Contains(r.Id)))
            db.ProductNodes.Remove(row);
    }

    /// <summary>Dhap 2: shob row update/insert; naam temp (dhap 3-e asol naam).</summary>
    public void Upsert()
    {
        var rootRow = existing.FirstOrDefault(r => r.ParentId is null);
        var rootNode = ProductTree.RootOf(input);
        var path = new List<ProductPathStep> { new(null, rootNode) };
        Write(rootNode, rootRow, parentRow: null, levelName: null, depth: 0, sortOrder: 0, path);
    }

    private void Write(ProductNode node, CatalogNode? row, CatalogNode? parentRow, string? levelName, int depth, int sortOrder, List<ProductPathStep> path)
    {
        var isNew = row is null;
        row ??= new CatalogNode { CreatedAt = now };
        if (isNew)
        {
            row.Product = entity;
            row.TenantId = entity.TenantId; // empty hole AppDbContext current tenant boshay
            row.Name = "~" + Guid.NewGuid().ToString("N"); // dhap 3-e asol naam
            db.ProductNodes.Add(row);
        }
        else if (!string.Equals(row.Name, node.Name, StringComparison.Ordinal) && parentRow is not null)
        {
            row.Name = "~" + row.Id; // rename: temp, jate sibling-er sathe unique index-e na lage
        }

        // Navigation dile EF ParentId nijei boshay (notun parent-er id save-er por ashe)
        row.Parent = parentRow;
        if (parentRow is null) row.ParentId = null;
        row.LevelName = levelName;
        row.Depth = (byte)depth;
        row.SortOrder = sortOrder;
        row.Price = node.Price;
        row.StockQty = node.StockQty;
        row.IsAvailable = node.InStock;
        row.Sku = string.IsNullOrWhiteSpace(node.Sku) ? null : node.Sku.Trim();
        row.IsLeaf = node.Children.Count == 0;
        row.EffectivePrice = ProductTree.EffectivePrice(path);
        row.EffectiveAvailable = path.All(s => s.Node.IsInStock);
        row.UpdatedAt = now;
        if (string.IsNullOrEmpty(row.Path)) row.Path = "/"; // dhap 3-e asol path
        SyncAttributes(row, node.Attributes);

        _written.Add((row, parentRow is null ? entity.Name : node.Name, parentRow));

        for (var i = 0; i < node.Children.Count; i++)
        {
            var child = node.Children[i];
            var childRow = child.NodeId > 0 && _existingById.TryGetValue(child.NodeId, out var r) ? r : null;
            path.Add(new ProductPathStep(node.ChildLevel, child));
            Write(child, childRow, row, node.ChildLevel?.Trim(), depth + 1, i, path);
            path.RemoveAt(path.Count - 1);
        }
    }

    private void SyncAttributes(CatalogNode row, IReadOnlyList<ProductDetail> desired)
    {
        var wanted = desired
            .Where(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Value))
            .GroupBy(d => d.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Last())
            .ToList();

        // Key (NodeId, Name) — ek naam hole update, notun hole add, na thakle remove
        foreach (var old in row.Attributes.Where(a => !wanted.Any(w => string.Equals(w.Name.Trim(), a.Name, StringComparison.OrdinalIgnoreCase))).ToList())
        {
            row.Attributes.Remove(old);
            if (old.NodeId > 0) db.NodeAttributes.Remove(old);
        }
        for (var i = 0; i < wanted.Count; i++)
        {
            var w = wanted[i];
            var attr = row.Attributes.FirstOrDefault(a => string.Equals(a.Name, w.Name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (attr is null)
            {
                attr = new NodeAttribute { TenantId = row.TenantId, Name = w.Name.Trim() };
                row.Attributes.Add(attr);
            }
            attr.Value = w.Value.Trim();
            attr.SortOrder = i;
        }
    }

    /// <summary>Dhap 3: id paoa geche — asol naam ar Path ("/root/child/.../").</summary>
    public void FinalizeNamesAndPaths()
    {
        foreach (var (row, finalName, parent) in _written) // parent age likha hoyeche (pre-order)
        {
            row.Name = finalName;
            row.Path = (parent?.Path ?? "/") + row.Id + "/";
        }
    }
}
