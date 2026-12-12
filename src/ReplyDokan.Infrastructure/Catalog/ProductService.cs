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
    /// <param name="search">Naam, alias, option value ba detail value-e khoje.</param>
    /// <param name="categoryIds">Dile shudhu ei category gulor product (sub-category shoho pathao).</param>
    public async Task<List<Product>> ListAsync(string? search = null, ISet<int>? categoryIds = null, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var query = db.Products.AsNoTracking();
        if (categoryIds is not null)
        {
            var ids = categoryIds.ToList();
            query = query.Where(p => p.CategoryId != null && ids.Contains(p.CategoryId.Value));
        }
        var products = await query.OrderBy(p => p.Name).ToListAsync(ct);
        products.ForEach(p => p.UpgradeLegacyVariants());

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
        || p.Options.Any(o => o.Values.Any(v => v.Contains(s, StringComparison.OrdinalIgnoreCase)))
        || p.Details.Any(d => d.Value.Contains(s, StringComparison.OrdinalIgnoreCase));

    public async Task<Product?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var p = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        p?.UpgradeLegacyVariants();
        return p;
    }

    /// <summary>Id 0 hole notun, na hole update. Naam, alias, option, detail normalize kore; variant option theke banay.</summary>
    public async Task<SaveResult> SaveAsync(Product input, CancellationToken ct = default)
    {
        var error = ProductRules.Validate(input);
        if (error is not null) return SaveResult.Fail(error);

        await using var db = dbFactory.CreateDbContext();

        var name = input.Name.Trim();
        var nameTaken = await db.Products.AnyAsync(p => p.Name == name && p.Id != input.Id, ct);
        if (nameTaken) return SaveResult.Fail($"A product named '{name}' already exists.");

        if (input.CategoryId is int categoryId && !await db.Categories.AnyAsync(c => c.Id == categoryId, ct))
            return SaveResult.Fail("The selected category no longer exists.");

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

    /// <summary>
    /// List theke druto edit: shudhu variant-er dam o stock (naam diye mile). Option/variant structure bodlay na.
    /// </summary>
    public async Task<SaveResult> UpdateVariantPricesAsync(int id, IReadOnlyList<ProductVariant> edited, CancellationToken ct = default)
    {
        if (edited.Any(v => v.Price < 0)) return SaveResult.Fail("Variant prices can't be negative.");

        await using var db = dbFactory.CreateDbContext();
        var p = await db.Products.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return SaveResult.Fail("Product not found.");
        p.UpgradeLegacyVariants();

        // Owned JSON collection: notun list assign korle EF column ta update kore.
        p.Variants = p.Variants.Select(v =>
        {
            var e = edited.FirstOrDefault(x => string.Equals(x.Name, v.Name, StringComparison.OrdinalIgnoreCase));
            return new ProductVariant
            {
                Name = v.Name,
                Selections = v.Selections.Select(s => new VariantSelection { Option = s.Option, Value = s.Value }).ToList(),
                Sku = v.Sku,
                Price = e is null ? v.Price : e.Price,
                InStock = e?.InStock ?? v.InStock,
            };
        }).ToList();
        p.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return SaveResult.Ok(id);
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
    public static string? Validate(Product input)
    {
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length == 0) return "Product name is required.";
        if (name.Length > 200) return "Product name can't be longer than 200 characters.";
        if (input.Price < 0) return "Price can't be negative.";
        if (input.Variants.Any(v => v.Price < 0)) return "Variant prices can't be negative.";

        input.UpgradeLegacyVariants();
        var options = VariantMatrix.Normalize(input.Options);
        if (options.Count > Product.MaxOptions)
            return $"A product can have at most {Product.MaxOptions} options (e.g. Color, Size, Fabric).";
        if (options.Any(o => o.Name.Length > 50)) return "Option names can't be longer than 50 characters.";
        if (options.Any(o => o.Values.Any(v => v.Length > 50))) return "Option values can't be longer than 50 characters.";
        var combos = VariantMatrix.CountCombinations(options);
        if (combos > Product.MaxVariants)
            return $"These options make {combos} combinations; the limit is {Product.MaxVariants}. Remove some values.";

        if (input.Details.Any(d => (d.Name ?? "").Trim().Length > 50)) return "Detail names can't be longer than 50 characters.";
        if (input.Details.Any(d => (d.Value ?? "").Trim().Length > 200)) return "Detail values can't be longer than 200 characters.";
        var detailNames = input.Details.Where(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Value))
            .Select(d => d.Name.Trim()).ToList();
        var dupDetail = detailNames.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (dupDetail is not null) return $"Detail '{dupDetail.Key}' is listed twice.";

        var clash = options.FirstOrDefault(o => detailNames.Contains(o.Name, StringComparer.OrdinalIgnoreCase));
        if (clash is not null) return $"'{clash.Name}' is used both as an option and as a detail. Keep one.";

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

        var options = VariantMatrix.Normalize(input.Options);
        entity.Options = options;
        entity.Variants = VariantMatrix.Build(options, input.Variants);
        foreach (var v in entity.Variants)
            v.Sku = string.IsNullOrWhiteSpace(v.Sku) ? null : v.Sku.Trim();

        entity.Details = input.Details
            .Where(d => !string.IsNullOrWhiteSpace(d.Name) && !string.IsNullOrWhiteSpace(d.Value))
            .Select(d => new ProductDetail { Name = d.Name.Trim(), Value = d.Value.Trim() })
            .ToList();

        entity.StockStatus = input.StockStatus;
        entity.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        entity.IsActive = input.IsActive;
    }
}
