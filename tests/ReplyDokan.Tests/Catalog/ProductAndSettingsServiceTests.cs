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
        Variants = [new() { Name = "M" }, new() { Name = "XL", Price = 950 }, new() { Name = "m" }],
    };

    [Fact]
    public async Task Create_normalizes_name_aliases_and_sizes()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();

        var result = await svc.SaveAsync(Kurti());

        Assert.True(result.Succeeded, result.Error);
        var saved = await svc.GetAsync(result.Id!.Value);
        Assert.NotNull(saved);
        Assert.Equal("Cotton Kurti", saved.Name);
        Assert.Equal(["kurti", "কুর্তি"], saved.Aliases);
        Assert.Equal(["M", "XL"], saved.Variants.Select(v => v.Name));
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
        edit.Options = [new() { Name = "Size", Values = ["L"] }];
        edit.Variants = [new() { Selections = [new() { Option = "Size", Value = "L" }], InStock = false }];
        Assert.True((await svc.SaveAsync(edit)).Succeeded);

        var reloaded = (await svc.GetAsync(id))!;
        Assert.Equal(900, reloaded.Price);
        Assert.Equal("L", Assert.Single(reloaded.Variants).Name);
        Assert.False(reloaded.Variants[0].InStock);

        Assert.True(await svc.DeleteAsync(id));
        Assert.Null(await svc.GetAsync(id));
    }

    [Fact]
    public async Task Saves_custom_options_details_and_category()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var categories = sp.GetRequiredService<CategoryService>();
        var svc = sp.GetRequiredService<ProductService>();
        var saree = (await categories.SaveAsync(new Category { Name = "Saree" })).Id!.Value;

        var input = new Product
        {
            Name = "Silk Saree", Price = 3200, CategoryId = saree,
            Options = [new() { Name = "Color", Values = ["Red", "Blue"] }, new() { Name = "Length", Values = ["5.5 yd", "6 yd"] }],
            Details = [new() { Name = "Fabric", Value = "Half silk" }, new() { Name = "", Value = "ignored" }],
        };
        input.Variants = VariantMatrix.Build(input.Options, []);
        input.Variants.Single(v => v.Name == "Blue / 6 yd").Price = 3500;

        var result = await svc.SaveAsync(input);
        Assert.True(result.Succeeded, result.Error);

        var saved = (await svc.GetAsync(result.Id!.Value))!;
        Assert.Equal(saree, saved.CategoryId);
        Assert.Equal(4, saved.Variants.Count);
        Assert.Equal(3500, saved.PriceFor("Blue / 6 yd"));
        Assert.Equal("Fabric", Assert.Single(saved.Details).Name);

        // Search option value diye-o pay
        Assert.Single(await svc.ListAsync("6 yd"));
        Assert.Single(await svc.ListAsync(categoryIds: new HashSet<int> { saree }));
    }

    [Fact]
    public async Task Rejects_too_many_combinations_and_option_detail_clash()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var svc = sp.GetRequiredService<ProductService>();
        var many = Enumerable.Range(1, 11).Select(i => i.ToString()).ToList();

        var tooMany = await svc.SaveAsync(new Product
        {
            Name = "X", Price = 1,
            Options = [new() { Name = "A", Values = many }, new() { Name = "B", Values = many }],
        });
        Assert.Contains("121 combinations", tooMany.Error);

        var clash = await svc.SaveAsync(new Product
        {
            Name = "Y", Price = 1,
            Options = [new() { Name = "Color", Values = ["Red"] }],
            Details = [new() { Name = "color", Value = "Red" }],
        });
        Assert.Contains("both as an option and as a detail", clash.Error);

        var fourOptions = await svc.SaveAsync(new Product
        {
            Name = "Z", Price = 1,
            Options = [new() { Name = "A", Values = ["1"] }, new() { Name = "B", Values = ["1"] }, new() { Name = "C", Values = ["1"] }, new() { Name = "D", Values = ["1"] }],
        });
        Assert.Contains("at most 3 options", fourOptions.Error);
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
