using System.Text;
using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Catalog;
using ReplyDokan.Core.Common;
using ReplyDokan.Infrastructure.Persistence;

namespace ReplyDokan.Infrastructure.Catalog;

public sealed record ImportError(int Line, string Message);

public sealed record ProductImportRow(
    int Line,
    string Name,
    List<string> Aliases,
    decimal? Price,
    string? ChildLevel,
    List<ProductNode> Children,
    List<ProductDetail> Details,
    StockStatus StockStatus,
    string? Description,
    bool IsActive)
{
    /// <summary>Preview-er jonno: "Color: Red, Blue → Size: M, L".</summary>
    public string Structure
    {
        get
        {
            if (Children.Count == 0) return "";
            var first = $"{ChildLevel}: {string.Join(", ", Children.Select(c => c.Name))}";
            var second = Children[0].Children;
            return second.Count == 0 ? first : $"{first} → {Children[0].ChildLevel}: {string.Join(", ", second.Select(c => c.Name))}";
        }
    }
}

public sealed record ImportPreview(List<ProductImportRow> Rows, List<ImportError> Errors)
{
    public bool CanImport => Rows.Count > 0 && Errors.Count == 0;
}

public sealed record ImportOutcome(int Created, int Updated);

/// <summary>
/// CSV theke product import. Duita dhap: <see cref="Parse"/> (validate + preview, DB-te kichu na),
/// tarpor <see cref="ImportAsync"/> (shob ba kichui na — ek SaveChanges).
/// Ek naame product age theke thakle update hoy.
///
/// Column (header lagbe, case ignore):
///   name*, price (optional), aliases, colors ("Red | Blue"), sizes ("M | L | XL:950"),
///   details ("Fabric: Silk | Length: 6 yards"), stock, description, active
/// colors + sizes duitai thakle: Color › Size (prottek color-er niche shob size).
/// Aro gobhir level (Fabric › Style › Color...) product page-er builder-e banano jay.
/// </summary>
public sealed class ProductCsvImporter(IAppDbContextFactory dbFactory, TimeProvider clock)
{
    public const int MaxRows = 2000;
    public const long MaxFileBytes = 1024 * 1024; // 1 MB

    private static readonly string[] Required = ["name"];

    public ImportPreview Parse(Stream stream)
    {
        var rows = new List<ProductImportRow>();
        var errors = new List<ImportError>();

        // Excel "CSV UTF-8" BOM shoho save kore; BOM na thakleo UTF-8 dhori.
        using var reader = new StreamReader(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
        using var csv = CsvParser.Read(reader).GetEnumerator();

        if (!csv.MoveNext())
        {
            errors.Add(new ImportError(1, "The file is empty, or the first line is not a header row (name, price, ...)."));
            return new ImportPreview(rows, errors);
        }

        // Column naam -> index
        var headerIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < csv.Current.Fields.Count; i++)
            headerIndex.TryAdd(csv.Current.Fields[i].Trim(), i);

        foreach (var r in Required.Where(r => !headerIndex.ContainsKey(r)))
            errors.Add(new ImportError(csv.Current.Line, $"Missing '{r}' column. Required column: name."));
        if (errors.Count > 0) return new ImportPreview(rows, errors);

        var seenNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        while (csv.MoveNext())
        {
            var record = csv.Current;
            var line = record.Line;
            if (rows.Count + errors.Count >= MaxRows)
            {
                errors.Add(new ImportError(line, $"You can import at most {MaxRows} products at a time."));
                break;
            }

            string? Get(string col) =>
                headerIndex.TryGetValue(col, out var i) && i < record.Fields.Count ? record.Fields[i].Trim() : null;

            var rowErrors = new List<string>();

            var name = (Get("name") ?? string.Empty).Trim();
            if (name.Length == 0) rowErrors.Add("name is empty");
            else if (name.Length > 200) rowErrors.Add("name is longer than 200 characters");
            else if (seenNames.TryGetValue(name, out var firstLine)) rowErrors.Add($"'{name}' also appears on line {firstLine}");
            else seenNames[name] = line;

            // Dam optional: khali = dam nai
            var priceText = Get("price");
            decimal? price = null;
            if (!string.IsNullOrWhiteSpace(priceText))
            {
                if (ProductText.TryParsePrice(priceText, out var parsed)) price = parsed;
                else rowErrors.Add($"price '{priceText}' is not a valid number");
            }

            var sizes = ProductText.ParseVariants(Get("sizes"), out var sizeErrors);
            rowErrors.AddRange(sizeErrors);
            var colors = ProductText.ParseList(Get("colors"));

            var details = ProductText.ParseDetails(Get("details"), out var detailErrors);
            rowErrors.AddRange(detailErrors);

            var stockText = Get("stock");
            if (!ProductText.TryParseStock(stockText, out var stock))
                rowErrors.Add($"stock '{stockText}' is not recognised (use in_stock / low / out)");

            var activeText = Get("active");
            if (!ProductText.TryParseBool(activeText, defaultValue: true, out var isActive))
                rowErrors.Add($"active '{activeText}' is not recognised (use yes / no)");

            var description = Get("description")?.Trim();
            if (description?.Length > 2000) rowErrors.Add("description is longer than 2000 characters");

            var (level, children) = BuildTree(colors, sizes);

            // Editor-er moto eki niyom (level, item shonkha, duplicate...)
            var candidate = new Product { Name = name, Price = price, Details = details, ChildLevel = level, Children = children };
            if (rowErrors.Count == 0 && ProductRules.Validate(candidate) is string ruleError)
                rowErrors.Add(ruleError.TrimEnd('.'));

            if (rowErrors.Count > 0)
            {
                errors.Add(new ImportError(line, string.Join("; ", rowErrors)));
                continue;
            }

            rows.Add(new ProductImportRow(
                line, name, ProductText.ParseList(Get("aliases")), price, candidate.ChildLevel, candidate.Children,
                candidate.Details, stock, string.IsNullOrWhiteSpace(description) ? null : description, isActive));
        }

        if (rows.Count == 0 && errors.Count == 0)
            errors.Add(new ImportError(2, "There are no products below the header row."));

        return new ImportPreview(rows, errors);
    }

    /// <summary>colors -> "Color" level; sizes -> "Size" level (colors thakle prottek color-er niche). "XL:950" = XL-er dam.</summary>
    private static (string? Level, List<ProductNode> Children) BuildTree(List<string> colors, List<ProductVariant> sizes)
    {
        List<ProductNode> SizeNodes() => sizes.Select(s => new ProductNode { Name = s.Name, Price = s.Price }).ToList();

        if (colors.Count > 0)
        {
            var nodes = colors.Select(c => new ProductNode
            {
                Name = c,
                ChildLevel = sizes.Count > 0 ? "Size" : null,
                Children = sizes.Count > 0 ? SizeNodes() : [],
            }).ToList();
            return ("Color", nodes);
        }
        return sizes.Count > 0 ? ("Size", SizeNodes()) : (null, []);
    }

    /// <summary>Shob product (ar tader tree row) ek transaction-e: hoy shob import hobe, na hole kichui na.</summary>
    public async Task<ImportOutcome> ImportAsync(IReadOnlyList<ProductImportRow> rows, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var existing = (await db.Products.ToListAsync(ct))
            .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var existingNodes = await ProductTreeStore.LoadAsync(db, existing.Values.Select(p => p.Id).ToList(), track: true, ct);

        var now = clock.GetUtcNow();
        int created = 0, updated = 0;
        var writers = new List<ProductTreeWriter>();

        foreach (var row in rows)
        {
            List<CatalogNode> nodes;
            if (!existing.TryGetValue(row.Name, out var entity))
            {
                entity = new Product { CreatedAt = now };
                db.Products.Add(entity);
                existing[row.Name] = entity;
                nodes = [];
                created++;
            }
            else
            {
                nodes = existingNodes.GetValueOrDefault(entity.Id) ?? [];
                updated++;
            }

            // CSV-e tree pura notun (purono row-er id nai), tai ager item gulo bodle jay
            var input = new Product
            {
                Name = row.Name,
                Aliases = row.Aliases,
                Price = row.Price,
                Details = row.Details,
                ChildLevel = row.ChildLevel,
                Children = row.Children,
                StockStatus = row.StockStatus,
                Description = row.Description,
                IsActive = row.IsActive,
            };
            ProductRules.CopyNormalized(input, entity);
            entity.UpdatedAt = now;
            writers.Add(new ProductTreeWriter(db, entity, input, nodes, now));
        }

        await ProductTreeStore.SaveAsync(db, writers, ct);
        return new ImportOutcome(created, updated);
    }}
