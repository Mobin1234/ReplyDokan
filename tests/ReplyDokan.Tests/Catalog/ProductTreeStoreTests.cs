using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Infrastructure.Catalog;
using ReplyDokan.Infrastructure.Persistence;

namespace ReplyDokan.Tests.Catalog;

/// <summary>ProductNodes row ⇄ tree: diff, path, effective price, rename, backfill.</summary>
public class ProductTreeStoreTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");

    private static Product Saree() => new()
    {
        Name = "Saree",
        Price = 500,
        Details = [new() { Name = "Type", Value = "শাড়ি" }],
        ChildLevel = "Fabric",
        Children =
        [
            new()
            {
                Name = "Silk", ChildLevel = "Style",
                Children = [new() { Name = "Party", ChildLevel = "Color", Children = [new() { Name = "Red", Price = 5000, StockQty = 3 }, new() { Name = "Blue" }] }],
            },
            new() { Name = "Katan", Price = 800, Sku = "KT-1" },
        ],
    };

    private static async Task<List<CatalogNode>> Rows(ServiceProvider sp, int productId)
    {
        await using var db = sp.GetRequiredService<IAppDbContextFactory>().CreateDbContext();
        return await db.ProductNodes.Include(n => n.Attributes).Where(n => n.ProductId == productId).ToListAsync();
    }

    [Fact]
    public async Task Save_writes_one_row_per_node_with_depth_path_and_effective_values()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();

        var r = await svc.SaveAsync(Saree());
        Assert.True(r.Succeeded, r.Error);

        var rows = await Rows(sp, r.Id!.Value);
        Assert.Equal(6, rows.Count); // root + Silk + Party + Red + Blue + Katan
        var root = rows.Single(n => n.ParentId is null);
        Assert.Equal("Saree", root.Name);
        Assert.Equal(0, root.Depth);
        Assert.Equal("শাড়ি", root.Attributes.Single().Value);

        var red = rows.Single(n => n.Name == "Red");
        var party = rows.Single(n => n.Name == "Party");
        var silk = rows.Single(n => n.Name == "Silk");
        Assert.Equal(3, red.Depth);
        Assert.Equal("Color", red.LevelName);
        Assert.Equal($"/{root.Id}/{silk.Id}/{party.Id}/{red.Id}/", red.Path);
        Assert.True(red.IsLeaf);
        Assert.False(party.IsLeaf);
        Assert.Equal(5000, red.EffectivePrice);
        Assert.Equal(500, rows.Single(n => n.Name == "Blue").EffectivePrice); // root theke inherit
        Assert.Equal(3, red.StockQty);
        Assert.Equal("KT-1", rows.Single(n => n.Name == "Katan").Sku);
        Assert.All(rows, n => Assert.Equal(TenantA, n.TenantId));
    }

    [Fact]
    public async Task Load_rebuilds_the_same_tree()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();
        var id = (await svc.SaveAsync(Saree())).Id!.Value;

        var p = (await svc.GetAsync(id))!;
        Assert.True(p.RootNodeId > 0);
        Assert.Equal(500, p.Price);
        Assert.Equal("Fabric", p.ChildLevel);
        Assert.Equal(["Silk", "Katan"], p.Children.Select(c => c.Name));
        Assert.Equal(["Red", "Blue"], p.Children[0].Children[0].Children.Select(c => c.Name));
        Assert.Equal(new[] { "Fabric", "Style", "Color" }, ProductTree.LevelNames(p).SelectMany(l => l));
        Assert.Equal(5000, p.PriceFor("Silk / Party / Red"));
        Assert.All(p.Children, c => Assert.True(c.NodeId > 0));
    }

    [Fact]
    public async Task Edit_keeps_ids_updates_deletes_subtrees_and_adds_new_nodes()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();
        var id = (await svc.SaveAsync(Saree())).Id!.Value;
        var before = await Rows(sp, id);

        var p = (await svc.GetAsync(id))!;
        p.Children[1].Price = 900;                              // Katan dam bodlano
        p.Children[0].Children.Clear();                         // Silk-er niche shob muche
        p.Children[0].ChildLevel = null;
        p.Children[0].Price = 2500;
        p.Children.Add(new ProductNode { Name = "Linen", Price = 650 }); // notun
        p.Details = [new() { Name = "Origin", Value = "Tangail" }];
        Assert.True((await svc.SaveAsync(p)).Succeeded);

        var after = await Rows(sp, id);
        Assert.Equal(4, after.Count); // root, Silk, Katan, Linen
        Assert.Equal(before.Single(n => n.Name == "Katan").Id, after.Single(n => n.Name == "Katan").Id);
        Assert.Equal(900, after.Single(n => n.Name == "Katan").EffectivePrice);
        Assert.True(after.Single(n => n.Name == "Silk").IsLeaf);
        Assert.Equal(2, after.Single(n => n.Name == "Linen").SortOrder);
        Assert.Equal("Origin", after.Single(n => n.ParentId is null).Attributes.Single().Name);
    }

    [Fact]
    public async Task Swapping_sibling_names_does_not_conflict()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();
        var id = (await svc.SaveAsync(Saree())).Id!.Value;

        var p = (await svc.GetAsync(id))!;
        (p.Children[0].Name, p.Children[1].Name) = (p.Children[1].Name, p.Children[0].Name);
        Assert.True((await svc.SaveAsync(p)).Succeeded);

        var reloaded = (await svc.GetAsync(id))!;
        Assert.Equal(["Katan", "Silk"], reloaded.Children.Select(c => c.Name));
        Assert.DoesNotContain(await Rows(sp, id), n => n.Name.StartsWith('~'));
    }

    [Fact]
    public async Task Zero_stock_marks_item_out_of_stock()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();
        var p = Saree();
        p.Children[1].StockQty = 0;
        var id = (await svc.SaveAsync(p)).Id!.Value;

        var katan = (await Rows(sp, id)).Single(n => n.Name == "Katan");
        Assert.False(katan.EffectiveAvailable);
        var loaded = (await svc.GetAsync(id))!;
        Assert.False(ProductTree.Sellable(loaded).Single(i => i.Name == "Katan").InStock);
        Assert.Contains("Katan — ৳800 (out of stock)", ProductDescriber.Describe(loaded));
        Assert.Contains("(3 in stock)", ProductDescriber.Describe(loaded));
    }

    [Fact]
    public async Task Deleting_product_removes_its_nodes()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();
        var id = (await svc.SaveAsync(Saree())).Id!.Value;
        await svc.DeleteAsync(id);
        Assert.Empty(await Rows(sp, id));
    }

    [Fact]
    public async Task Backfill_moves_legacy_json_columns_to_rows_once()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        int id;
        await using (var db = sp.GetRequiredService<IAppDbContextFactory>().CreateDbContext())
        {
            // ProductNodes-er age-r format: shob Products row-er JSON column-e
            var legacy = new Product
            {
                Name = "Kurti", LegacyPrice = 850,
                LegacyDetails = [new() { Name = "Fabric", Value = "Cotton" }],
                LegacyChildLevel = "Size",
                LegacyChildren = [new() { Name = "M" }, new() { Name = "XL", Price = 950 }, new() { Name = " xl " }],
            };
            db.Products.Add(legacy);
            await db.SaveChangesAsync();
            id = legacy.Id;

            Assert.Equal(1, await ProductTreeBackfill.RunAsync(db, TimeProvider.System, NullLogger.Instance));
        }
        await using (var db = sp.GetRequiredService<IAppDbContextFactory>().CreateDbContext())
            Assert.Equal(0, await ProductTreeBackfill.RunAsync(db, TimeProvider.System, NullLogger.Instance));

        var p = (await sp.GetRequiredService<ProductService>().GetAsync(id))!;
        Assert.Equal(850, p.Price);
        Assert.Equal("Size", p.ChildLevel);
        Assert.Equal(["M", "XL"], p.Children.Select(c => c.Name)); // duplicate " xl " bad
        Assert.Equal(950, p.PriceFor("XL"));
        Assert.False(p.HasLegacyData);
    }
}
