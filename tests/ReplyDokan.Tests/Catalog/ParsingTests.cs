using ReplyDokan.Core.Catalog;
using ReplyDokan.Core.Common;

namespace ReplyDokan.Tests.Catalog;

public class CsvParserTests
{
    private static List<CsvParser.CsvRow> Parse(string text) => CsvParser.Read(new StringReader(text)).ToList();

    [Fact]
    public void Handles_quotes_commas_newlines_and_escaped_quotes()
    {
        var rows = Parse("name,description\r\n\"Kurti, cotton\",\"line1\nline2 \"\"best\"\"\"\r\nShirt,plain\r\n");

        Assert.Equal(3, rows.Count);
        Assert.Equal(["Kurti, cotton", "line1\nline2 \"best\""], rows[1].Fields);
        Assert.Equal(["Shirt", "plain"], rows[2].Fields);
        Assert.Equal(4, rows[2].Line); // multi-line field-er por line number thik thake
    }

    [Fact]
    public void Detects_semicolon_delimiter_strips_bom_and_skips_blank_lines()
    {
        var rows = Parse("﻿name;price\n\nKurti;850\n;\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal("name", rows[0].Fields[0]);
        Assert.Equal(["Kurti", "850"], rows[1].Fields);
    }
}

public class ProductTextTests
{
    [Theory]
    [InlineData("850", 850)]
    [InlineData("৳1,250", 1250)]
    [InlineData("950 tk", 950)]
    [InlineData("৮৫০", 850)]
    [InlineData("99.50", 99.5)]
    public void Parses_seller_style_prices(string text, double expected)
    {
        Assert.True(ProductText.TryParsePrice(text, out var price));
        Assert.Equal((decimal)expected, price);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-50")]
    public void Rejects_bad_prices(string text) => Assert.False(ProductText.TryParsePrice(text, out _));

    [Fact]
    public void Parses_sizes_with_optional_price_override()
    {
        var variants = ProductText.ParseVariants("M | L | XL:950 | m", out var errors);

        Assert.Empty(errors);
        Assert.Equal(["M", "L", "XL"], variants.Select(v => v.Name));
        Assert.Equal([null, null, 950m], variants.Select(v => v.Price));
        Assert.Equal("M | L | XL:950", ProductText.FormatVariants(variants));
    }

    [Fact]
    public void Item_price_falls_back_to_base_price()
    {
        var p = new Product { Price = 850, ChildLevel = "Size", Children = [new() { Name = "M" }, new() { Name = "XL", Price = 950 }] };

        Assert.Equal(850, p.PriceFor("m"));
        Assert.Equal(950, p.PriceFor("XL"));
        Assert.Equal(850, p.PriceFor(null));
        Assert.Equal(850, p.PriceFor("XXL")); // nai emon size -> base
    }

    [Fact]
    public void Aliases_split_on_comma_or_pipe_and_dedupe()
    {
        Assert.Equal(["kurti", "কুর্তি", "long kurti"], ProductText.ParseList("kurti, কুর্তি | long kurti, KURTI"));
    }
}
