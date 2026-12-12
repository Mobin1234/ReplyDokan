using Microsoft.Extensions.DependencyInjection;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Core.Settings;
using ReplyDokan.Infrastructure.Catalog;
using ReplyDokan.Infrastructure.Settings;

namespace ReplyDokan.Tests.Catalog;

/// <summary>Task 2.1-2.3: product CRUD (alias, size) ar shop settings save/reload.</summary>
public class ProductServiceTests
{
    private static readonly Guid TenantA = Guid.NewGuid();
    private static readonly Guid TenantB = Guid.NewGuid();

    private static Product Kurti() => new()
    {
        Name = "  Cotton Kurti ",
        Price = 850,
        Aliases = ["kurti", " কুর্তি ", "KURTI", ""],
        ChildLevel = " Size ",
        Children = [new() { Name = " M " }, new() { Name = "XL", Price = 950 }],
    };

    [Fact]
    public async Task Create_normalizes_name_aliases_and_levels()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();

        var result = await svc.SaveAsync(Kurti());

        Assert.True(result.Succeeded, result.Error);
        var saved = await svc.GetAsync(result.Id!.Value);
        Assert.NotNull(saved);
        Assert.Equal("Cotton Kurti", saved.Name);
        Assert.Equal(["kurti", "কুর্তি"], saved.Aliases);
        Assert.Equal("Size", saved.ChildLevel);
        Assert.Equal(["M", "XL"], saved.Children.Select(c => c.Name));
        Assert.Equal(950, saved.PriceFor("XL"));
        Assert.Equal(TenantA, saved.TenantId);
    }

    [Fact]
    public async Task Duplicate_name_in_same_shop_is_rejected()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();
        await svc.SaveAsync(Kurti());

        var second = await svc.SaveAsync(new Product { Name = "Cotton Kurti", Price = 1 });

        Assert.False(second.Succeeded);
        Assert.Contains("already", second.Error);
    }

    [Fact]
    public async Task Update_edit_and_delete()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();
        var id = (await svc.SaveAsync(Kurti())).Id!.Value;

        var edit = (await svc.GetAsync(id))!;
        edit.Price = 900;
        edit.Children = [new() { Name = "L", InStock = false }];
        Assert.True((await svc.SaveAsync(edit)).Succeeded);

        var reloaded = (await svc.GetAsync(id))!;
        Assert.Equal(900, reloaded.Price);
        Assert.Equal("L", Assert.Single(reloaded.Children).Name);
        Assert.False(reloaded.Children[0].InStock);

        Assert.True(await svc.DeleteAsync(id));
        Assert.Null(await svc.GetAsync(id));
    }

    [Fact]
    public async Task Saves_a_deep_custom_structure()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();

        var input = new Product
        {
            Name = "Saree", Price = 500,
            Details = [new() { Name = "Type", Value = "Saree" }, new() { Name = "", Value = "ignored" }],
            ChildLevel = "Fabric",
            Children =
            [
                new()
                {
                    Name = "Silk", ChildLevel = "Style",
                    Children = [new() { Name = "Party", ChildLevel = "Color", Children = [new() { Name = "Red", Price = 5000 }, new() { Name = "Blue", Price = 5200 }] }],
                },
                new() { Name = "Katan", Price = 800, Attributes = [new() { Name = "Weave", Value = "Benarasi" }] },
            ],
        };

        var result = await svc.SaveAsync(input);
        Assert.True(result.Succeeded, result.Error);

        var saved = (await svc.GetAsync(result.Id!.Value))!;
        Assert.Equal(5200, saved.PriceFor("Silk / Party / Blue"));
        Assert.Equal(800, saved.PriceFor("Katan"));
        Assert.Equal("Type", Assert.Single(saved.Details).Name);
        Assert.Equal(3, ProductTree.Sellable(saved).Count);

        // Je kono level-er naam ba attribute diye search
        Assert.Single(await svc.ListAsync("party"));
        Assert.Single(await svc.ListAsync("benarasi"));
    }

    [Fact]
    public async Task Saves_items_without_any_price()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();

        Assert.True((await svc.SaveAsync(new Product { Name = "Saree" })).Succeeded);

        var r = await svc.SaveAsync(new Product
        {
            Name = "Panjabi", ChildLevel = "Size", Children = [new() { Name = "M", Price = 1350 }, new() { Name = "XL" }],
        });
        Assert.True(r.Succeeded, r.Error);
        var p = (await svc.GetAsync(r.Id!.Value))!;
        Assert.Null(p.PriceFor("XL"));
        Assert.Equal(1350, p.PriceFor("M"));
    }

    [Fact]
    public async Task Other_tenant_cannot_read_or_delete()
    {
        var db = Guid.NewGuid().ToString();
        int id;
        await using (var a = TestHost.Create(db, TenantA))
            id = (await a.GetRequiredService<ProductService>().SaveAsync(Kurti())).Id!.Value;

        await using var b = TestHost.Create(db, TenantB);
        var svc = b.GetRequiredService<ProductService>();
        Assert.Null(await svc.GetAsync(id));
        Assert.False(await svc.DeleteAsync(id));
    }

    [Fact]
    public async Task Search_matches_name_or_alias()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();
        await svc.SaveAsync(Kurti());
        await svc.SaveAsync(new Product { Name = "Panjabi", Price = 1350, Aliases = ["পাঞ্জাবি"] });

        Assert.Equal("Panjabi", Assert.Single(await svc.ListAsync("পাঞ্জা")).Name);
        Assert.Equal("Cotton Kurti", Assert.Single(await svc.ListAsync("KURTI")).Name);
    }
}

public class ShopSettingsServiceTests
{
    [Fact]
    public async Task Defaults_then_save_and_reload()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), Guid.NewGuid());
        var svc = sp.GetRequiredService<ShopSettingsService>();

        var s = await svc.GetAsync();
        Assert.Equal(70, s.DeliveryChargeInsideDhaka);
        Assert.Equal(130, s.DeliveryChargeOutsideDhaka);

        s.DeliveryChargeInsideDhaka = 60;
        s.PaymentInfo = "bKash 01700000000";
        s.CommentReplyTemplate = "Hi {name}, check your inbox";
        Assert.True((await svc.SaveAsync(s)).Succeeded);

        var reloaded = await svc.GetAsync();
        Assert.Equal(60, reloaded.DeliveryChargeInsideDhaka);
        Assert.Equal("bKash 01700000000", reloaded.PaymentInfo);
        Assert.Equal("Hi Rupa, check your inbox", reloaded.RenderCommentReply("Rupa"));
    }

    [Fact]
    public async Task Rejects_negative_charge_and_empty_template()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), Guid.NewGuid());
        var svc = sp.GetRequiredService<ShopSettingsService>();

        Assert.False((await svc.SaveAsync(new ShopSettings { DeliveryChargeInsideDhaka = -1 })).Succeeded);
        Assert.False((await svc.SaveAsync(new ShopSettings { CommentReplyTemplate = "  " })).Succeeded);
    }
}
