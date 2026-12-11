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
    public async Task<List<Product>> ListAsync(string? search = null, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var products = await db.Products.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);

        // Alias JSON-er bhitore khujte memory-te filter (ek shop-e product kom, MVP-te jothesto).
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            products = products
                .Where(p => p.Name.Contains(s, StringComparison.OrdinalIgnoreCase)
                         || p.Aliases.Any(a => a.Contains(s, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }
        return products;
    }

    public async Task<Product?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        return await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    /// <summary>Id 0 hole notun, na hole update. Naam, alias, size normalize kore.</summary>
    public async Task<SaveResult> SaveAsync(Product input, CancellationToken ct = default)
    {
        var name = input.Name.Trim();
        if (name.Length == 0) return SaveResult.Fail("Product name is required.");
        if (name.Length > 200) return SaveResult.Fail("Product name can't be longer than 200 characters.");
        if (input.Price < 0) return SaveResult.Fail("Price can't be negative.");
        if (input.Variants.Any(v => v.Price < 0)) return SaveResult.Fail("Size prices can't be negative.");

        await using var db = dbFactory.CreateDbContext();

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

        entity.Name = name;
        entity.Aliases = input.Aliases.Select(a => a.Trim()).Where(a => a.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        entity.Price = input.Price;
        entity.Variants = input.Variants
            .Where(v => !string.IsNullOrWhiteSpace(v.Name))
            .GroupBy(v => v.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProductVariant { Name = g.Key, Price = g.First().Price, InStock = g.First().InStock })
            .ToList();
        entity.StockStatus = input.StockStatus;
        entity.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        entity.IsActive = input.IsActive;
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
