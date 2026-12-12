using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Infrastructure.Persistence;

namespace ReplyDokan.Infrastructure.Catalog;

public sealed record SaveResult(bool Succeeded, int? Id, string? Error)
{
    public static SaveResult Ok(int id) => new(true, id, null);
    public static SaveResult Fail(string error) => new(false, null, error);
}

/// <summary>Product CRUD. Shob query current tenant-e filter hoy (AppDbContext global filter).</summary>
public sealed class ProductService(IAppDbContextFactory dbFactory, TimeProvider clock)
{
    /// <param name="search">Naam, alias, attribute ba je kono level-er item-er naam-e khoje.</param>
    public async Task<List<Product>> ListAsync(string? search = null, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var products = await db.Products.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);
        products.ForEach(p => p.UpgradeToTree());

        // JSON column-er bhitore khujte memory-te filter (ek shop-e product kom, MVP-te jothesto).
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            products = products.Where(p => Matches(p, s)).ToList();
        }
        return products;
    }

    public static bool Matches(Product p, string s) =>
        p.Name.Contains(s, StringComparison.OrdinalIgnoreCase)
        || p.Aliases.Any(a => a.Contains(s, StringComparison.OrdinalIgnoreCase))
        || p.Details.Any(d => d.Value.Contains(s, StringComparison.OrdinalIgnoreCase))
        || NodesMatch(p.Children, s);

    private static bool NodesMatch(IEnumerable<ProductNode> nodes, string s) =>
        nodes.Any(n => n.Name.Contains(s, StringComparison.OrdinalIgnoreCase)
                       || n.Attributes.Any(a => a.Value.Contains(s, StringComparison.OrdinalIgnoreCase))
                       || NodesMatch(n.Children, s));

    public async Task<Product?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var p = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        p?.UpgradeToTree();
        return p;
    }

    /// <summary>Id 0 hole notun, na hole update. Naam, alias, attribute, tree normalize o validate kore.</summary>
    public async Task<SaveResult> SaveAsync(Product input, CancellationToken ct = default)
    {
        var error = ProductRules.Validate(input);
        if (error is not null) return SaveResult.Fail(error);

        await using var db = dbFactory.CreateDbContext();

        var name = input.Name.Trim();
        var nameTaken = await db.Products.AnyAsync(p => p.Name == name && p.Id != input.Id, ct);
        if (nameTaken) return SaveResult.Fail($"A product named '{name}' already exists.");

        Product entity;
        var now = clock.GetUtcNow();
        if (input.Id == 0)
        {
            entity = new Product { CreatedAt = now };
            db.Products.Add(entity);
        }
        else
        {
            entity = await db.Products.FirstOrDefaultAsync(p => p.Id == input.Id, ct)
                ?? throw new InvalidOperationException("Product not found.");
        }

        ProductRules.CopyNormalized(input, entity);
        entity.UpdatedAt = now;

        await db.SaveChangesAsync(ct);
        return SaveResult.Ok(entity.Id);
    }

    public async Task SetActiveAsync(int id, bool isActive, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var p = await db.Products.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return;
        p.IsActive = isActive;
        p.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var p = await db.Products.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return false;
        db.Products.Remove(p);
        await db.SaveChangesAsync(ct);
        return true;
    }
}

/// <summary>Product validation o normalization — editor ar CSV import duijaygay ek niyom.</summary>
public static class ProductRules
{
    /// <summary>Input-ke normalize kore (trim, khali bad) tarpor bhul khoje. Bhul na thakle null.</summary>
    public static string? Validate(Product input)
    {
        input.UpgradeToTree();

        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length == 0) return "Product name is required.";
        if (name.Length > 200) return "Product name can't be longer than 200 characters.";
        if (input.Price < 0) return "Price can't be negative.";

        input.Details = NormalizeAttributes(input.Details);
        if (input.Details.Any(d => d.Name.Length > 50 || d.Value.Length > 200))
            return "Attribute names can be up to 50 characters and values up to 200.";
        var dup = input.Details.GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (dup is not null) return $"Attribute '{dup.Key}' is listed twice.";

        ProductTree.Normalize(input.Children);
        if (input.Children.Count == 0) input.ChildLevel = null;
        var treeError = ProductTree.Validate(input);
        if (treeError is not null) return treeError;

        // Prottek bikri-joggo item-er (nije ba upore) dam thakte hobe
        var noPrice = ProductTree.Sellable(input).FirstOrDefault(i => i.Price is null);
        if (noPrice is not null)
        {
            return noPrice.Path.Count == 1
                ? "Set a price for the product."
                : $"Set a price for '{string.Join(" › ", noPrice.Path.Select(s => s.Node.Name))}' or one of the levels above it.";
        }
        return null;
    }

    /// <summary>Validate-er por call korun. input theke entity-te porishkar value copy kore.</summary>
    public static void CopyNormalized(Product input, Product entity)
    {
        entity.Name = input.Name.Trim();
        entity.CategoryId = input.CategoryId;
        entity.Aliases = input.Aliases.Select(a => a.Trim()).Where(a => a.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        entity.Price = input.Price;
        entity.Details = NormalizeAttributes(input.Details);
        entity.ChildLevel = input.Children.Count == 0 ? null : input.ChildLevel?.Trim();
        entity.Children = input.Children;
        entity.Options = [];   // purono format ar rakhi na
        entity.Variants = [];
        entity.StockStatus = input.StockStatus;
        entity.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        entity.IsActive = input.IsActive;
    }

    private static List<ProductDetail> NormalizeAttributes(IEnumerable<ProductDetail>? attributes) =>
        (attributes ?? [])
            .Where(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Value))
            .Select(d => new ProductDetail { Name = d.Name.Trim(), Value = d.Value.Trim() })
            .ToList();
}
