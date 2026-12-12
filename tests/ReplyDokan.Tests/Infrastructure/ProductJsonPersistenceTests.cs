using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Infrastructure.Persistence;
using ReplyDokan.Tests.Tenancy;

namespace ReplyDokan.Tests.Infrastructure;

/// <summary>Asol SQL Server-e product tree (Children JSON) round-trip. Docker lage.</summary>
[Collection(SqlServerCollection.Name)]
[Trait("Category", "Integration")]
public class ProductJsonPersistenceTests(SqlServerFixture fixture)
{
    private AppDbContext Db(Guid tenant) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fixture.ConnectionString).Options,
        new FixedTenantContext(tenant));

    [Fact]
    public async Task Deep_tree_round_trips_and_change_tracking_saves_edits()
    {
        var tenant = Guid.NewGuid();
        int id;
        await using (var db = Db(tenant))
        {
            var p = new Product
            {
                Name = "Saree " + Guid.NewGuid().ToString("N")[..6], Price = 500,
                Details = [new() { Name = "Type", Value = "শাড়ি" }],
                ChildLevel = "Fabric",
                Children =
                [
                    new() { Name = "Silk", ChildLevel = "Style", Children = [new() { Name = "Party", ChildLevel = "Color", Children = [new() { Name = "Red", Price = 5000 }] }] },
                    new() { Name = "Katan", Price = 800 },
                ],
            };
            db.Products.Add(p);
            await db.SaveChangesAsync();
            id = p.Id;
        }

        await using (var db = Db(tenant))
        {
            var p = await db.Products.SingleAsync(x => x.Id == id);
            Assert.Equal(5000, p.PriceFor("Silk / Party / Red"));
            Assert.Equal("শাড়ি", p.Details.Single().Value);

            // Nested item bodlale (in-place) EF comparer change dhore save kore
            p.Children[0].Children[0].Children[0].Price = 5500;
            await db.SaveChangesAsync();
        }

        await using (var db = Db(tenant))
        {
            var p = await db.Products.SingleAsync(x => x.Id == id);
            Assert.Equal(5500, p.PriceFor("Silk / Party / Red"));
        }
    }

    [Fact]
    public async Task Legacy_variant_json_without_selections_still_loads()
    {
        var tenant = Guid.NewGuid();
        int id;
        await using (var db = Db(tenant))
        {
            var p = new Product { Name = "Legacy " + Guid.NewGuid().ToString("N")[..6], Price = 850 };
            db.Products.Add(p);
            await db.SaveChangesAsync();
            id = p.Id;
            // Phase 2-er prothom version-er format: Selections nai, Options NULL
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Products SET Variants = N'[{{\"InStock\":true,\"Name\":\"M\",\"Price\":null}},{{\"InStock\":true,\"Name\":\"XL\",\"Price\":950}}]', Options = NULL WHERE Id = {id}");
        }

        await using (var db = Db(tenant))
        {
            var p = await db.Products.SingleAsync(x => x.Id == id);
            p.UpgradeToTree();
            Assert.Equal("Size", p.ChildLevel);
            Assert.Equal(950, p.PriceFor("XL"));
        }
    }
}
