using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Infrastructure.Persistence;

namespace ReplyDokan.Infrastructure.Catalog;

/// <summary>Current shop-er category tree — path o inherit kora attribute shoho.</summary>
public sealed class CategoryCatalog
{
    private readonly Dictionary<int, Category> _byId;

    public CategoryCatalog(IEnumerable<Category> categories)
    {
        _byId = categories.ToDictionary(c => c.Id);
        Flat = CategoryTree.Flatten(_byId.Values);
    }

    /// <summary>Tree order-e, depth shoho.</summary>
    public IReadOnlyList<(Category Category, int Depth)> Flat { get; }

    public IReadOnlyCollection<Category> All => _byId.Values;

    public Category? Find(int? id) => id is int i && _byId.TryGetValue(i, out var c) ? c : null;

    public string Path(int? id) => id is int i && _byId.ContainsKey(i) ? CategoryTree.Path(_byId, i) : string.Empty;

    public List<AttributeTemplate> EffectiveAttributes(int? id) =>
        id is int i && _byId.ContainsKey(i) ? CategoryTree.EffectiveAttributes(_byId, i) : [];

    public int ChildCount(int id) => _byId.Values.Count(c => c.ParentId == id);

    /// <summary>Tree order-e shorashori child; null = root level.</summary>
    public IReadOnlyList<Category> Children(int? parentId) =>
        Flat.Where(f => parentId is null ? f.Depth == 0 : f.Category.ParentId == parentId)
            .Select(f => f.Category)
            .ToList();

    public int Depth(int id) => Flat.FirstOrDefault(f => f.Category.Id == id).Depth;

    public List<Category> Chain(int? id) =>
        id is int i && _byId.ContainsKey(i) ? CategoryTree.Chain(_byId, i) : [];

    /// <summary>
    /// Path theke product-er naam suggest: Saree › Silk › Party -> "Party Silk Saree".
    /// </summary>
    public string SuggestProductName(int? id) => string.Join(" ", Chain(id).Select(c => c.Name).Reverse());

    /// <summary>Prottek category-te koto product (sub-category shoho).</summary>
    public Dictionary<int, int> CountWithDescendants(IEnumerable<Product> products)
    {
        var direct = products.Where(p => p.CategoryId is not null)
            .GroupBy(p => p.CategoryId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
        return _byId.Keys.ToDictionary(id => id, id => WithDescendants(id).Sum(d => direct.GetValueOrDefault(d)));
    }

    /// <summary>Ei category ar tar shob sub-category-r id (product filter-er jonno).</summary>
    public HashSet<int> WithDescendants(int id)
    {
        var result = new HashSet<int> { id };
        bool added;
        do
        {
            added = false;
            foreach (var c in _byId.Values)
                if (c.ParentId is int p && result.Contains(p) && result.Add(c.Id)) added = true;
        } while (added);
        return result;
    }
}

public sealed class CategoryService(IAppDbContextFactory dbFactory, TimeProvider clock)
{
    public async Task<CategoryCatalog> GetCatalogAsync(CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var categories = await db.Categories.AsNoTracking().ToListAsync(ct);
        foreach (var c in categories)
        {
            c.Attributes ??= [];
            foreach (var a in c.Attributes) a.Values ??= [];
        }
        return new CategoryCatalog(categories);
    }

    public async Task<SaveResult> SaveAsync(Category input, CancellationToken ct = default)
    {
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length == 0) return SaveResult.Fail("Category name is required.");
        if (name.Length > 100) return SaveResult.Fail("Category name can't be longer than 100 characters.");
        if (name.Contains('>') || name.Contains('›')) return SaveResult.Fail("Category name can't contain '>'.");

        await using var db = dbFactory.CreateDbContext();
        var all = await db.Categories.AsNoTracking().ToListAsync(ct);
        var byId = all.ToDictionary(c => c.Id);

        if (input.ParentId is int parentId)
        {
            if (!byId.ContainsKey(parentId)) return SaveResult.Fail("Parent category not found.");
            if (input.Id != 0)
            {
                if (parentId == input.Id) return SaveResult.Fail("A category can't be its own parent.");
                var descendants = new CategoryCatalog(all).WithDescendants(input.Id);
                if (descendants.Contains(parentId)) return SaveResult.Fail("A category can't be moved under its own sub-category.");
            }
            var depth = CategoryTree.Chain(byId, parentId).Count + 1;
            if (depth > Category.MaxDepth) return SaveResult.Fail($"Categories can be at most {Category.MaxDepth} levels deep.");
        }

        var duplicate = all.Any(c => c.Id != input.Id && c.ParentId == input.ParentId
                                     && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
        if (duplicate) return SaveResult.Fail($"'{name}' already exists at this level.");

        var attributes = NormalizeAttributes(input.Attributes, out var attrError);
        if (attrError is not null) return SaveResult.Fail(attrError);

        var now = clock.GetUtcNow();
        Category entity;
        if (input.Id == 0)
        {
            entity = new Category { CreatedAt = now, SortOrder = all.Count(c => c.ParentId == input.ParentId) };
            db.Categories.Add(entity);
        }
        else
        {
            entity = await db.Categories.FirstOrDefaultAsync(c => c.Id == input.Id, ct)
                ?? throw new InvalidOperationException("Category not found.");
        }

        entity.Name = name;
        entity.ParentId = input.ParentId;
        entity.Attributes = attributes;
        entity.UpdatedAt = now;

        await db.SaveChangesAsync(ct);
        return SaveResult.Ok(entity.Id);
    }

    /// <summary>Sub-category thakle delete hoy na. Product gulo thake, shudhu "Uncategorized" hoye jay.</summary>
    public async Task<SaveResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var entity = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (entity is null) return SaveResult.Fail("Category not found.");

        if (await db.Categories.AnyAsync(c => c.ParentId == id, ct))
            return SaveResult.Fail("Delete or move its sub-categories first.");

        foreach (var p in await db.Products.Where(p => p.CategoryId == id).ToListAsync(ct))
            p.CategoryId = null;

        db.Categories.Remove(entity);
        await db.SaveChangesAsync(ct);
        return SaveResult.Ok(id);
    }

    /// <summary>"Saree &gt; Jamdani" -> ["Saree", "Jamdani"]. Separator: &gt; › /</summary>
    public static List<string> SplitPath(string? path) =>
        (path ?? string.Empty)
            .Split(['>', '›', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => p.Length > 0)
            .Select(p => p.Length > 100 ? p[..100] : p)
            .ToList();

    /// <summary>
    /// Path-er category khuje dey, na thakle (tracked context-e) notun banay — CSV import-er jonno.
    /// <paramref name="known"/> = context-e load kora + ei import-e banano category. SaveChanges caller kore,
    /// tai product-er shathe ek transaction-e save hoy.
    /// </summary>
    internal static Category? FindOrCreatePath(AppDbContext db, List<Category> known, IReadOnlyList<string> parts, DateTimeOffset now)
    {
        Category? parent = null;
        foreach (var name in parts.Take(Category.MaxDepth))
        {
            var existing = known.FirstOrDefault(c => IsChildOf(c, parent)
                                                     && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                existing = new Category { Name = name, Parent = parent, ParentId = parent?.Id is > 0 ? parent.Id : null, CreatedAt = now, UpdatedAt = now };
                db.Categories.Add(existing);
                known.Add(existing);
            }
            parent = existing;
        }
        return parent;
    }

    private static bool IsChildOf(Category c, Category? parent) =>
        parent is null
            ? c.ParentId is null && c.Parent is null
            : ReferenceEquals(c.Parent, parent) || (parent.Id > 0 && c.ParentId == parent.Id);

    internal static List<AttributeTemplate> NormalizeAttributes(IEnumerable<AttributeTemplate> attributes, out string? error)
    {
        error = null;
        var result = new List<AttributeTemplate>();
        foreach (var a in attributes)
        {
            var name = (a.Name ?? string.Empty).Trim();
            if (name.Length == 0) continue;
            if (name.Length > 50) { error = $"Attribute name '{name[..20]}...' is too long (max 50 characters)."; return []; }
            if (result.Any(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                error = $"Attribute '{name}' is listed twice.";
                return [];
            }
            result.Add(new AttributeTemplate
            {
                Name = name,
                Kind = a.Kind,
                Values = (a.Values ?? []).Select(v => (v ?? string.Empty).Trim()).Where(v => v.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Take(100).ToList(),
            });
        }
        return result;
    }
}
