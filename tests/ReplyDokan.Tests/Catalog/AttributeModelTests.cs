using ReplyDokan.Core.Catalog;

namespace ReplyDokan.Tests.Catalog;

public class VariantMatrixTests
{
    private static ProductOption Opt(string name, params string[] values) => new() { Name = name, Values = [.. values] };

    [Fact]
    public void Builds_every_combination_in_option_order()
    {
        var variants = VariantMatrix.Build([Opt("Color", "Red", "Blue"), Opt("Size", "M", "L")], []);

        Assert.Equal(["Red / M", "Red / L", "Blue / M", "Blue / L"], variants.Select(v => v.Name));
        Assert.All(variants, v => Assert.Equal(2, v.Selections.Count));
        Assert.All(variants, v => Assert.True(v.InStock));
    }

    [Fact]
    public void Keeps_price_stock_and_sku_when_a_value_is_added()
    {
        var before = VariantMatrix.Build([Opt("Color", "Red", "Blue")], []);
        before[0].Price = 900; before[0].Sku = "R-1";
        before[1].InStock = false;

        var after = VariantMatrix.Build([Opt("Color", "Red", "Blue", "Green")], before);

        Assert.Equal(900, after.Single(v => v.Name == "Red").Price);
        Assert.Equal("R-1", after.Single(v => v.Name == "Red").Sku);
        Assert.False(after.Single(v => v.Name == "Blue").InStock);
        Assert.Null(after.Single(v => v.Name == "Green").Price);
    }

    [Fact]
    public void Adding_a_second_option_carries_prices_to_matching_combinations()
    {
        var before = VariantMatrix.Build([Opt("Size", "M", "XL")], []);
        before.Single(v => v.Name == "XL").Price = 950;

        var after = VariantMatrix.Build([Opt("Size", "M", "XL"), Opt("Color", "Red", "Blue")], before);

        Assert.Equal(950, after.Single(v => v.Name == "XL / Red").Price);
        Assert.Equal(950, after.Single(v => v.Name == "XL / Blue").Price);
        Assert.Null(after.Single(v => v.Name == "M / Red").Price);
    }

    [Fact]
    public void Normalize_trims_dedupes_and_drops_empty_options()
    {
        var options = VariantMatrix.Normalize([Opt(" Color ", "Red", " red", ""), Opt("", "X"), Opt("Size"), Opt("color", "Blue")]);

        var color = Assert.Single(options);
        Assert.Equal("Color", color.Name);
        Assert.Equal(["Red", "Blue"], color.Values);
    }

    [Fact]
    public void No_options_means_no_variants() => Assert.Empty(VariantMatrix.Build([], []));
}

public class CategoryTreeTests
{
    private static Dictionary<int, Category> Tree()
    {
        var saree = new Category
        {
            Id = 1, Name = "Saree",
            Attributes =
            [
                new() { Name = "Color", Kind = AttributeKind.Option, Values = ["Red", "Blue"] },
                new() { Name = "Fabric", Kind = AttributeKind.Detail, Values = ["Silk", "Cotton"] },
            ],
        };
        var jamdani = new Category
        {
            Id = 2, Name = "Jamdani", ParentId = 1,
            Attributes = [new() { Name = "color", Kind = AttributeKind.Option, Values = ["Blue", "Golden"] }, new() { Name = "Thread count", Kind = AttributeKind.Detail }],
        };
        var kids = new Category { Id = 3, Name = "Kids" };
        return new() { [1] = saree, [2] = jamdani, [3] = kids };
    }

    [Fact]
    public void Path_walks_from_root()
    {
        Assert.Equal("Saree › Jamdani", CategoryTree.Path(Tree(), 2));
        Assert.Equal("Saree", CategoryTree.Path(Tree(), 1));
    }

    [Fact]
    public void Sub_category_inherits_and_merges_parent_attributes()
    {
        var attrs = CategoryTree.EffectiveAttributes(Tree(), 2);

        Assert.Equal(["Color", "Fabric", "Thread count"], attrs.Select(a => a.Name));
        Assert.Equal(["Red", "Blue", "Golden"], attrs[0].Values);
        Assert.Equal(AttributeKind.Detail, attrs[1].Kind);
    }

    [Fact]
    public void Flatten_lists_children_under_their_parent()
    {
        var flat = CategoryTree.Flatten(Tree().Values);

        Assert.Equal([("Kids", 0), ("Saree", 0), ("Jamdani", 1)], flat.Select(f => (f.Category.Name, f.Depth)));
    }

    [Fact]
    public void Cycle_in_data_does_not_hang()
    {
        var t = Tree();
        t[1].ParentId = 2; // Saree -> Jamdani -> Saree
        Assert.Equal(2, CategoryTree.Chain(t, 2).Count);
    }
}
