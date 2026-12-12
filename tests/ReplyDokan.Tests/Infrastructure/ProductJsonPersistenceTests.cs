using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Core.Tenants;
using ReplyDokan.Infrastructure.Catalog;
using ReplyDokan.Infrastructure.Persistence;
using ReplyDokan.Tests.Tenancy;

namespace ReplyDokan.Tests.Infrastructure;

/// <summary>Asol SQL Server-e product tree (ProductNodes) — transaction, unique index, rowversion. Docker lage.</summary>
[Collection(SqlServerCollection.Name)]
[Trait("Category", "Integration")]
public class ProductJsonPersistenceTests(SqlServerFixture fixture)
{
    private sealed class Factory(string cs, ITenantContext tenant) : IAppDbContextFactory
    {
        public AppDbContext CreateDbContext() =>
            new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs).Options, tenant);
    }

    private ProductService Service(Guid tenant) =>
        new(new Factory(fixture.ConnectionString, new FixedTenantContext(tenant)), TimeProvider.System);

    private static Product Saree() => new()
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

    [Fact]
    public async Task Deep_tree_round_trips_and_edits_including_name_swap()
    {
        var svc = Service(Guid.NewGuid());
        var r = await svc.SaveAsync(Saree());
        Assert.True(r.Succeeded, r.Error);

        var p = (await svc.GetAsync(r.Id!.Value))!;
        Assert.Equal(5000, p.PriceFor("Silk / Party / Red"));
        Assert.Equal("শাড়ি", p.Details.Single().Value);

        p.Children[0].Children[0].Children[0].Price = 5500;
        (p.Children[0].Name, p.Children[1].Name) = (p.Children[1].Name, p.Children[0].Name); // unique index swap
        Assert.True((await svc.SaveAsync(p)).Succeeded);

        p = (await svc.GetAsync(r.Id!.Value))!;
        Assert.Equal(5500, p.PriceFor("Katan / Party / Red"));
        Assert.Equal(["Katan", "Silk"], p.Children.Select(c => c.Name));
    }

    [Fact]
    public async Task Stale_version_is_reported_as_conflict()
    {
        var svc = Service(Guid.NewGuid());
        var id = (await svc.SaveAsync(Saree())).Id!.Value;

        var tabA = (await svc.GetAsync(id))!;
        var tabB = (await svc.GetAsync(id))!;
        Assert.NotNull(tabA.Version);

        tabA.Price = 600;
        Assert.True((await svc.SaveAsync(tabA)).Succeeded);

        tabB.Price = 700;
        var conflict = await svc.SaveAsync(tabB);
        Assert.False(conflict.Succeeded);
        Assert.Contains("Someone else changed this product", conflict.Error);
        Assert.Equal(600, (await svc.GetAsync(id))!.Price);
    }
}
