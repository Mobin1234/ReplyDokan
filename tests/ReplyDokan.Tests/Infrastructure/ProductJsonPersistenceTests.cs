using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Infrastructure.Persistence;
using ReplyDokan.Tests.Tenancy;

namespace ReplyDokan.Tests.Infrastructure;

/// <summary>Asol SQL Server-e option/variant/detail JSON column round-trip. Docker lage.</summary>
[Collection(SqlServerCollection.Name)]
[Trait("Category", "Integration")]
public class ProductJsonPersistenceTests(SqlServerFixture fixture)
{
    private AppDbContext Db(Guid tenant) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fixture.ConnectionString).Options,
        new FixedTenantContext(tenant));

    [Fact]
    public async Task Options_variants_details_and_category_round_trip()
    {
        var tenant = Guid.NewGuid();
        int id;
        await using (var db = Db(tenant))
        {
            var cat = new Category
            {
                Name = "Saree " + Guid.NewGuid().ToString("N")[..6],
                Attributes = [new() { Name = "Color", Kind = AttributeKind.Option, Values = ["Red", "Blue"] }],
            };
            var p = new Product
            {
                Name = "Silk Saree " + Guid.NewGuid().ToString("N")[..6], Price = 3200, Category = cat,
                Options = [new() { Name = "Color", Values = ["Red", "Blue"] }],
                Details = [new() { Name = "Fabric", Value = "Half silk" }],
            };
            p.Variants = VariantMatrix.Build(p.Options, []);
            p.Variants[1].Price = 3500;
            db.Products.Add(p);
            await db.SaveChangesAsync();
            id = p.Id;
        }

        await using (var db = Db(tenant))
        {
            var p = await db.Products.Include(x => x.Category).SingleAsync(x => x.Id == id);
            Assert.Equal(["Red", "Blue"], p.Options.Single().Values);
            Assert.Equal("Blue", p.Variants[1].Selections.Single().Value);
            Assert.Equal(3500, p.PriceFor("Blue"));
            Assert.Equal("Half silk", p.Details.Single().Value);
            Assert.Equal(AttributeKind.Option, p.Category!.Attributes.Single().Kind);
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
            // Phase 2-er prothom version-er format: Selections nai
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Products SET Variants = N'[{{\"InStock\":true,\"Name\":\"M\",\"Price\":null}},{{\"InStock\":true,\"Name\":\"XL\",\"Price\":950}}]', Options = NULL WHERE Id = {id}");
        }

        await using (var db = Db(tenant))
        {
            var p = await db.Products.SingleAsync(x => x.Id == id);
            p.UpgradeLegacyVariants();
            Assert.Equal(["M", "XL"], p.Options.Single().Values);
            Assert.Equal(950, p.PriceFor("XL"));
        }
    }
}
