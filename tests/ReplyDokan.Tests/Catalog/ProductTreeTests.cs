using ReplyDokan.Core.Catalog;

namespace ReplyDokan.Tests.Catalog;

/// <summary>Puro customizable structure: je kono level-e thama, je kono level-e dam/attribute.</summary>
public class ProductTreeTests
{
    private static ProductNode N(string name, decimal? price = null, string? level = null, params ProductNode[] children) =>
        new() { Name = name, Price = price, ChildLevel = level, Children = [.. children] };

    /// <summary>Saree ৳500 › Fabric: Silk (› Style: Party (› Color: Red ৳5,000, Blue ৳5,200), Slim), Katan ৳800</summary>
    private static Product Saree() => new()
    {
        Name = "Saree", Price = 500,
        Details = [new() { Name = "Type", Value = "Saree" }],
        ChildLevel = "Fabric",
        Children =
        [
            N("Silk", null, "Style",
                N("Party", null, "Color", N("Red", 5000), N("Blue", 5200)),
                N("Slim")),
            N("Katan", 800),
        ],
    };

    [Fact]
    public void Single_level_product_is_one_sellable_item()
    {
        var p = new Product { Name = "Saree", Price = 500, Details = [new() { Name = "Type", Value = "Silk saree" }, new() { Name = "Color", Value = "Red" }] };

        var item = Assert.Single(ProductTree.Sellable(p));
        Assert.Equal(500, item.Price);
        Assert.Equal("", item.Name);
        Assert.Equal(["Type", "Color"], item.Attributes.Select(a => a.Name));
        Assert.Null(ProductRulesValidate(p));
    }

    [Fact]
    public void Leaves_are_sellable_with_inherited_price()
    {
        var items = ProductTree.Sellable(Saree());

        Assert.Equal(["Silk / Party / Red", "Silk / Party / Blue", "Silk / Slim", "Katan"], items.Select(i => i.Name));
        Assert.Equal([5000m, 5200m, 500m, 800m], items.Select(i => i.Price!.Value));
        Assert.Equal("Fabric: Silk · Style: Party · Color: Red", items[0].Choices);
        Assert.Equal(5200, Saree().PriceFor("Silk / Party / Blue"));
        Assert.Equal(5200, Saree().PriceFor("blue"));
        Assert.Equal(500, Saree().PriceFor(null));
    }

    [Fact]
    public void Out_of_stock_flows_down_and_attributes_override()
    {
        var p = Saree();
        p.Children[0].InStock = false; // Silk
        p.Children[0].Attributes = [new() { Name = "Type", Value = "Silk saree" }];

        var items = ProductTree.Sellable(p);
        Assert.False(items.Single(i => i.Name == "Silk / Party / Red").InStock);
        Assert.True(items.Single(i => i.Name == "Katan").InStock);
        Assert.Equal("Silk saree", items[0].Attributes.Single(a => a.Name == "Type").Value);
        Assert.Equal("Saree", items.Single(i => i.Name == "Katan").Attributes.Single().Value);
    }

    [Fact]
    public void Level_names_and_price_range()
    {
        var p = Saree();

        Assert.Equal([["Fabric"], ["Style"], ["Color"]], ProductTree.LevelNames(p));
        Assert.Equal("৳500 – ৳5,200", ProductTree.FormatPriceRange(p));
        Assert.Equal(6, ProductTree.CountNodes(p.Children)); // Silk, Party, Red, Blue, Slim, Katan
        Assert.Equal(3, ProductTree.Depth(p.Children));
    }

    [Theory]
    [InlineData("missing-level", "Give the level under 'Silk' a name")]
    [InlineData("duplicate", "appears twice under 'Party'")]
    [InlineData("empty-name", "Every Style under 'Silk' needs a name")]
    public void Validation_explains_what_is_wrong(string kind, string expected)
    {
        var p = Saree();
        switch (kind)
        {
            case "missing-level": p.Children[0].ChildLevel = " "; break;
            case "duplicate": p.Children[0].Children[0].Children.Add(N("red", 1)); break;
            case "empty-name": p.Children[0].Children.Add(N("  ")); break;
        }

        Assert.Contains(expected, ProductRulesValidate(p));
    }

    [Fact]
    public void Ai_text_shows_price_on_the_level_where_it_is_set()
    {
        var p = new Product
        {
            Name = "Saree", ChildLevel = "Type",
            Children =
            [
                new() { Name = "Silk", Price = 100, ChildLevel = "Color", Attributes = [new() { Name = "Fabric", Value = "Excellent" }],
                        Children = [N("Red"), N("Blue", 120)] },
                N("Lenin"),
            ],
        };

        var text = ProductDescriber.Describe(p);
        var lines = text.Split('\n').Select(l => l.TrimEnd()).ToList();

        Assert.Equal("Saree", lines[0]); // product-e dam nai — header-e ৳100 dekhabe na
        Assert.Contains("- Type: Silk — ৳100 [Fabric: Excellent]", lines);
        Assert.Contains("  - Color: Red", lines);          // Silk theke inherit, alada dam na
        Assert.Contains("  - Color: Blue — ৳120", lines);  // nijer dam
        Assert.Contains("- Type: Lenin — price not listed", lines);
    }

    [Fact]
    public void Price_is_optional_at_every_level()
    {
        var p = Saree();
        p.Price = null; // Slim-er upore kothao dam nai
        Assert.Null(ProductRulesValidate(p));
        Assert.Null(ProductTree.Sellable(p).Single(i => i.Name == "Silk / Slim").Price);
        Assert.Contains("Slim — price not listed", ProductDescriber.Describe(p));
        Assert.Null(ProductRulesValidate(new Product { Name = "Saree" }));
    }

    [Fact]
    public void Price_only_on_leaves_is_valid_without_product_price()
    {
        var p = new Product { Name = "Panjabi", ChildLevel = "Size", Children = [N("M", 1350), N("XL", 1450)] };
        Assert.Null(ProductRulesValidate(p));
        Assert.Equal("৳1,350 – ৳1,450", ProductTree.FormatPriceRange(p));
    }

    [Fact]
    public void Deep_clone_gets_new_ids()
    {
        var silk = Saree().Children[0];
        var copy = silk.DeepClone();

        Assert.Equal("Party", copy.Children[0].Name);
        Assert.NotEqual(silk.Id, copy.Id);
        Assert.NotEqual(silk.Children[0].Children[0].Id, copy.Children[0].Children[0].Id);
    }

    [Fact]
    public void Legacy_options_and_variants_become_levels()
    {
        var p = new Product
        {
            Name = "Kurti", Price = 850,
            Options = [new() { Name = "Color", Values = ["Red", "Blue"] }, new() { Name = "Size", Values = ["M", "XL"] }],
        };
        p.Variants = VariantMatrix.Build(p.Options, []);
        p.Variants.Single(v => v.Name == "Blue / XL").Price = 950;
        p.Variants.Single(v => v.Name == "Red / M").InStock = false;

        p.UpgradeToTree();

        Assert.Equal("Color", p.ChildLevel);
        Assert.Equal("Size", p.Children[0].ChildLevel);
        Assert.Empty(p.Options);
        Assert.Empty(p.Variants);
        Assert.Equal(950, p.PriceFor("Blue / XL"));
        Assert.Equal(850, p.PriceFor("Red / XL"));
        Assert.False(ProductTree.Sellable(p).Single(i => i.Name == "Red / M").InStock);
    }

    [Fact]
    public void Oldest_size_only_variants_become_a_size_level()
    {
        var p = new Product
        {
            Price = 850, Options = null!, Details = null!, Children = null!,
            Variants = [new() { Name = "M", Selections = null! }, new() { Name = "XL", Price = 950, Selections = null! }],
        };

        p.UpgradeToTree();

        Assert.Equal("Size", p.ChildLevel);
        Assert.Equal(["M", "XL"], p.Children.Select(c => c.Name));
        Assert.Equal(950, p.PriceFor("XL"));
        Assert.Empty(p.Details);
    }

    [Fact]
    public void Describer_lists_every_item_with_choices_and_price()
    {
        var p = Saree();
        p.Aliases = ["sharee", "শাড়ি"];
        p.Children[0].Children[0].Children[1].InStock = false; // Blue

        var text = ProductDescriber.Describe(p);

        Assert.Contains("Saree — ৳500 (unless a type below says otherwise)", text);
        Assert.Contains("Also called: sharee, শাড়ি", text);
        Assert.Contains("Type: Saree", text);
        Assert.Contains("Customer chooses: Fabric → Style → Color", text);
        Assert.Contains("- Fabric: Silk\n  - Style: Party\n    - Color: Red — ৳5,000", text.Replace("\r\n", "\n"));
        Assert.Contains("    - Color: Blue — ৳5,200 (out of stock)", text);
        Assert.Contains("  - Style: Slim\r\n", text.Replace("\r\n", "\n").Replace("\n", "\r\n")); // ৳500 product theke, line-e dam na
        Assert.Contains("- Fabric: Katan — ৳800", text);
    }

    [Fact]
    public void Describer_for_single_item()
    {
        var p = new Product { Name = "Saree", Price = 500, Details = [new() { Name = "Color", Value = "Red" }] };
        var text = ProductDescriber.Describe(p);

        Assert.StartsWith("Saree — ৳500", text);
        Assert.Contains("Color: Red", text);
        Assert.DoesNotContain("Customer chooses", text);
    }

    private static string? ProductRulesValidate(Product p) => ReplyDokan.Infrastructure.Catalog.ProductRules.Validate(p);
}
