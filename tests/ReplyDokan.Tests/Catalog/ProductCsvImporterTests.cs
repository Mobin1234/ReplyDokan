using System.Text;
using Microsoft.Extensions.DependencyInjection;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Infrastructure.Catalog;

namespace ReplyDokan.Tests.Catalog;

/// <summary>Task 2.4: 20 product-er CSV import hoy.</summary>
public class ProductCsvImporterTests
{
    private static readonly Guid TenantA = Guid.NewGuid();
    private static readonly Guid TenantB = Guid.NewGuid();

    private static Stream Csv(string text) => new MemoryStream(Encoding.UTF8.GetBytes(text));

    private static Stream SampleFile() =>
        File.OpenRead(TestHost.RepoFile("src", "ReplyDokan.Web", "wwwroot", "samples", "products-sample.csv"));

    [Fact]
    public async Task Sample_csv_imports_20_products()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var importer = sp.GetRequiredService<ProductCsvImporter>();

        var preview = importer.Parse(SampleFile());
        Assert.Empty(preview.Errors);
        Assert.Equal(20, preview.Rows.Count);

        var outcome = await importer.ImportAsync(preview.Rows);
        Assert.Equal(new ImportOutcome(20, 0), outcome);

        var products = await sp.GetRequiredService<ProductService>().ListAsync();
        Assert.Equal(20, products.Count);

        var kurti = products.Single(p => p.Name == "Cotton Kurti");
        Assert.Equal(850, kurti.Price);
        Assert.Contains("কুর্তি", kurti.Aliases);
        Assert.Equal(950, kurti.PriceFor("XL"));
        Assert.Equal("Soft cotton, comfortable for summer", kurti.Description);

        Assert.Equal(StockStatus.OutOfStock, products.Single(p => p.Name == "Eid Special Panjabi").StockStatus);
        Assert.False(products.Single(p => p.Name == "Old Winter Shawl").IsActive);
    }

    [Fact]
    public async Task Reimport_updates_existing_by_name_instead_of_duplicating()
    {
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var importer = sp.GetRequiredService<ProductCsvImporter>();
        await importer.ImportAsync(importer.Parse(SampleFile()).Rows);

        var outcome = await importer.ImportAsync(importer.Parse(Csv("name,price\ncotton kurti,900\nNew Item,100\n")).Rows);

        Assert.Equal(new ImportOutcome(1, 1), outcome);
        var products = await sp.GetRequiredService<ProductService>().ListAsync();
        Assert.Equal(21, products.Count);
        Assert.Equal(900, products.Single(p => p.Name.Equals("cotton kurti", StringComparison.OrdinalIgnoreCase)).Price);
    }

    [Fact]
    public void Reports_errors_with_line_numbers_and_blocks_import()
    {
        var csv = "name,price,stock\nKurti,850,in_stock\n,500,\nShirt,abc,\nKurti,100,\nPant,300,maybe\n";
        using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);

        var preview = sp.GetRequiredService<ProductCsvImporter>().Parse(Csv(csv));

        Assert.False(preview.CanImport);
        Assert.Equal([3, 4, 5, 6], preview.Errors.Select(e => e.Line));
        Assert.Contains("name is empty", preview.Errors[0].Message);
        Assert.Contains("price 'abc'", preview.Errors[1].Message);
        Assert.Contains("line 2", preview.Errors[2].Message);
        Assert.Contains("stock 'maybe'", preview.Errors[3].Message);
    }

    [Fact]
    public void Missing_required_column_is_reported()
    {
        using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var preview = sp.GetRequiredService<ProductCsvImporter>().Parse(Csv("price,aliases\n500,kurti\n"));

        Assert.Single(preview.Errors);
        Assert.Contains("Missing 'name' column", preview.Errors[0].Message);
    }

    [Fact]
    public void Price_column_and_values_are_optional()
    {
        using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var importer = sp.GetRequiredService<ProductCsvImporter>();

        var noColumn = importer.Parse(Csv("name,aliases\nKurti,kurti\n"));
        Assert.True(noColumn.CanImport);
        Assert.Null(noColumn.Rows[0].Price);

        var emptyValue = importer.Parse(Csv("name,price\nKurti,\nSaree,500\n"));
        Assert.True(emptyValue.CanImport);
        Assert.Equal([null, 500m], emptyValue.Rows.Select(r => r.Price));
    }

    [Fact]
    public async Task Imports_colors_sizes_and_details_as_levels()
    {
        var csv = "name,price,colors,sizes,details\n" +
                  "Silk Saree,3200,Red | Blue,,\"Fabric: Half silk | Length: 6 yards, with blouse\"\n" +
                  "Jamdani,6500,,,\n" +
                  "Kurti,850,Red | Black,M | XL:950,\n";
        await using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var importer = sp.GetRequiredService<ProductCsvImporter>();

        var preview = importer.Parse(Csv(csv));
        Assert.Empty(preview.Errors);
        Assert.Equal("Color: Red, Black → Size: M, XL", preview.Rows[2].Structure);
        Assert.Equal(new ImportOutcome(3, 0), await importer.ImportAsync(preview.Rows));

        var products = await sp.GetRequiredService<ProductService>().ListAsync();

        var saree = products.Single(p => p.Name == "Silk Saree");
        Assert.Equal("Color", saree.ChildLevel);
        Assert.Equal(["Red", "Blue"], saree.Children.Select(c => c.Name));
        Assert.Equal("6 yards, with blouse", saree.Details[1].Value);

        Assert.Single(ProductTree.Sellable(products.Single(p => p.Name == "Jamdani")));

        var kurti = products.Single(p => p.Name == "Kurti");
        Assert.Equal(["Red / M", "Red / XL", "Black / M", "Black / XL"], ProductTree.Sellable(kurti).Select(i => i.Name));
        Assert.Equal(950, kurti.PriceFor("Black / XL"));
        Assert.Equal(850, kurti.PriceFor("Red / M"));
    }
    [Fact]
    public void Bad_details_are_reported()
    {
        using var sp = TestHost.Create(Guid.NewGuid().ToString(), TenantA);
        var preview = sp.GetRequiredService<ProductCsvImporter>().Parse(Csv("name,price,details\nX,10,Fabric silk\n"));

        Assert.Contains("should look like 'Name: Value'", Assert.Single(preview.Errors).Message);
    }

    [Fact]
    public async Task Imported_products_are_invisible_to_other_tenants()
    {
        var db = Guid.NewGuid().ToString();
        await using (var a = TestHost.Create(db, TenantA))
        {
            var importer = a.GetRequiredService<ProductCsvImporter>();
            await importer.ImportAsync(importer.Parse(SampleFile()).Rows);
        }

        await using var b = TestHost.Create(db, TenantB);
        Assert.Empty(await b.GetRequiredService<ProductService>().ListAsync());

        // B same naame nijer product rakhte pare
        var importerB = b.GetRequiredService<ProductCsvImporter>();
        var outcome = await importerB.ImportAsync(importerB.Parse(Csv("name,price\nCotton Kurti,700\n")).Rows);
        Assert.Equal(new ImportOutcome(1, 0), outcome);
    }
}
