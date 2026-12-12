using Microsoft.Extensions.DependencyInjection;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Infrastructure.Catalog;

namespace ReplyDokan.Tests.Catalog;

public class CategoryServiceTests
{
    private static readonly Guid TenantA = Guid.NewGuid();
    private static readonly Guid TenantB = Guid.NewGuid();

    private static async Task<int> Add(CategoryService svc, string name, int? parentId = null, params AttributeTemplate[] attrs)
    {
        var r = await svc.SaveAsync(new Category { Name = name, ParentId = parentId, Attributes = [.. attrs] });
        Assert.True(r.Succeeded, r.Error);
        return r.Id!.Value;
    }

    [Fact]
    public async Task Builds_a_tree_with_inherited_attributes()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<CategoryService>();

        var saree = await Add(svc, "Saree", null, new AttributeTemplate { Name = "Color", Values = ["Red", "Blue", "red"] });
        var jamdani = await Add(svc, "Jamdani", saree, new AttributeTemplate { Name = "Fabric", Kind = AttributeKind.Detail, Values = ["Cotton"] });

        var catalog = await svc.GetCatalogAsync();
        Assert.Equal("Saree › Jamdani", catalog.Path(jamdani));
        Assert.Equal(["Red", "Blue"], catalog.Find(saree)!.Attributes[0].Values);
        Assert.Equal(["Color", "Fabric"], catalog.EffectiveAttributes(jamdani).Select(a => a.Name));
        Assert.Equal([saree, jamdani], catalog.WithDescendants(saree).Order());
    }

    [Fact]
    public async Task Rejects_duplicates_cycles_and_too_deep_trees()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<CategoryService>();
        var a = await Add(svc, "A");
        var b = await Add(svc, "B", a);
        var c = await Add(svc, "C", b);
        await Add(svc, "D", c);

        Assert.Contains("already exists", (await svc.SaveAsync(new Category { Name = "b", ParentId = a })).Error);
        Assert.Contains("own sub-category", (await svc.SaveAsync(new Category { Id = a, Name = "A", ParentId = c })).Error);
        Assert.Contains("own parent", (await svc.SaveAsync(new Category { Id = a, Name = "A", ParentId = a })).Error);
        var deepest = (await svc.GetCatalogAsync()).All.Single(x => x.Name == "D").Id;
        Assert.Contains("levels deep", (await svc.SaveAsync(new Category { Name = "E", ParentId = deepest })).Error);
        Assert.Contains("listed twice", (await svc.SaveAsync(new Category
        {
            Name = "X", Attributes = [new() { Name = "Color" }, new() { Name = "color" }],
        })).Error);
    }

    [Fact]
    public async Task Delete_keeps_products_and_blocks_when_sub_categories_exist()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<CategoryService>();
        var products = sp.GetRequiredService<ProductService>();
        var saree = await Add(svc, "Saree");
        var jamdani = await Add(svc, "Jamdani", saree);
        var pid = (await products.SaveAsync(new Product { Name = "Dhakai", Price = 6500, CategoryId = jamdani })).Id!.Value;

        Assert.Contains("sub-categories", (await svc.DeleteAsync(saree)).Error);

        Assert.True((await svc.DeleteAsync(jamdani)).Succeeded);
        var p = await products.GetAsync(pid);
        Assert.NotNull(p);
        Assert.Null(p.CategoryId);
    }

    [Fact]
    public async Task Catalog_counts_products_under_each_node_and_suggests_names()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<CategoryService>();
        var products = sp.GetRequiredService<ProductService>();
        var saree = await Add(svc, "Saree");
        var silk = await Add(svc, "Silk", saree);
        var party = await Add(svc, "Party", silk);
        var katan = await Add(svc, "Katan", saree);
        await products.SaveAsync(new Product { Name = "A", Price = 1, CategoryId = party });
        await products.SaveAsync(new Product { Name = "B", Price = 1, CategoryId = party });
        await products.SaveAsync(new Product { Name = "C", Price = 1, CategoryId = katan });

        var catalog = await svc.GetCatalogAsync();
        var counts = catalog.CountWithDescendants(await products.ListAsync());

        Assert.Equal(3, counts[saree]);
        Assert.Equal(2, counts[silk]);
        Assert.Equal(2, counts[party]);
        Assert.Equal(["Katan", "Silk"], catalog.Children(saree).Select(c => c.Name).Order());
        Assert.Equal("Party Silk Saree", catalog.SuggestProductName(party));
        Assert.Equal(2, catalog.Depth(party));
    }

    [Fact]
    public async Task Quick_variant_price_update_changes_only_price_and_stock()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var products = sp.GetRequiredService<ProductService>();
        var input = new Product { Name = "Party Silk Saree", Price = 5000, Options = [new() { Name = "Color", Values = ["Red", "Blue"] }] };
        var id = (await products.SaveAsync(input)).Id!.Value;

        var result = await products.UpdateVariantPricesAsync(id,
            [new() { Name = "Blue", Price = 5200, InStock = true }, new() { Name = "red", Price = null, InStock = false }]);

        Assert.True(result.Succeeded, result.Error);
        var p = (await products.GetAsync(id))!;
        Assert.Equal(5200, p.PriceFor("Blue"));
        Assert.Equal(5000, p.PriceFor("Red"));
        Assert.False(p.Variants.Single(v => v.Name == "Red").InStock);
        Assert.Equal("Color", p.Variants[0].Selections.Single().Option);
        Assert.False((await products.UpdateVariantPricesAsync(id, [new() { Name = "Blue", Price = -1 }])).Succeeded);
    }

    [Fact]
    public async Task Categories_are_per_shop()
    {
        var db = Guid.NewGuid().ToString();
        await using (var a = TestHost.Create(db, TenantA))
            await Add(a.GetRequiredService<CategoryService>(), "Saree");

        await using var b = TestHost.Create(db, TenantB);
        var svcB = b.GetRequiredService<CategoryService>();
        Assert.Empty((await svcB.GetCatalogAsync()).All);
        await Add(svcB, "Saree"); // same naam onno shop-e cholbe
    }
}
