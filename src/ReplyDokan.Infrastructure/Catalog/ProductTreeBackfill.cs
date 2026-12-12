using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Infrastructure.Persistence;

namespace ReplyDokan.Infrastructure.Catalog;

/// <summary>
/// Ekbarer data migration: ProductNodes-er age-r product (JSON column: Children/Details/Price, ba aro purono
/// Options/Variants) row-e niye ase. App start-e chole; kaj na thakle kichu kore na (idempotent).
/// Shob shop-er jonno (tenant filter bad), tai tenant context chara call korun.
/// </summary>
public static class ProductTreeBackfill
{
    public static async Task<int> RunAsync(AppDbContext db, TimeProvider clock, ILogger logger, CancellationToken ct = default)
    {
        var pending = await db.Products.IgnoreQueryFilters()
            .Where(p => !db.ProductNodes.IgnoreQueryFilters().Any(n => n.ProductId == p.Id))
            .ToListAsync(ct);
        if (pending.Count == 0) return 0;

        var now = clock.GetUtcNow();
        var writers = new List<ProductTreeWriter>();
        foreach (var p in pending)
        {
            p.LoadFromLegacyColumns();

            // Purono data-y validation chilo na: naam trim, ek level-e duplicate naam bad (unique index)
            ProductTree.Normalize(p.Children);
            DedupeSiblings(p.Children);
            if (p.Children.Count == 0) p.ChildLevel = null;
            else p.ChildLevel = string.IsNullOrWhiteSpace(p.ChildLevel) ? "Type" : p.ChildLevel;

            var input = new Product
            {
                Name = p.Name, TenantId = p.TenantId,
                Price = p.Price, Details = p.Details, ChildLevel = p.ChildLevel, Children = p.Children,
                StockStatus = p.StockStatus,
            };
            p.ClearLegacyColumns();
            writers.Add(new ProductTreeWriter(db, p, input, [], now));
        }

        await ProductTreeStore.SaveAsync(db, writers, ct);
        logger.LogInformation("Product tree backfill: {Count} products moved to ProductNodes", pending.Count);
        return pending.Count;
    }

    private static void DedupeSiblings(List<ProductNode> nodes)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        nodes.RemoveAll(n => n.Name.Length == 0 || !seen.Add(n.Name));
        foreach (var n in nodes)
        {
            if (n.Children.Count > 0 && string.IsNullOrWhiteSpace(n.ChildLevel)) n.ChildLevel = "Type";
            DedupeSiblings(n.Children);
        }
    }
}
