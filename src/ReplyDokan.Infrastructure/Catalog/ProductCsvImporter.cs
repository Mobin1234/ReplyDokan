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
    decimal Price,
    List<ProductVariant> Variants,
    StockStatus StockStatus,
    string? Description,
    bool IsActive);

public sealed record ImportPreview(List<ProductImportRow> Rows, List<ImportError> Errors)
{
    public bool CanImport => Rows.Count > 0 && Errors.Count == 0;
}

public sealed record ImportOutcome(int Created, int Updated);

/// <summary>
/// CSV theke product import. Duita dhap: <see cref="Parse"/> (validate + preview, DB-te kichu na),
/// tarpor <see cref="ImportAsync"/> (shob ba kichui na — ek transaction/SaveChanges).
/// Ek naame product age theke thakle update hoy.
///
/// Column (header lagbe, case ignore): name*, price*, aliases, sizes, stock, description, active
/// </summary>
public sealed class ProductCsvImporter(IAppDbContextFactory dbFactory, TimeProvider clock)
{
    public const int MaxRows = 2000;
    public const long MaxFileBytes = 1024 * 1024; // 1 MB

    private static readonly string[] Required = ["name", "price"];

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
            errors.Add(new ImportError(csv.Current.Line, $"Missing '{r}' column. Required columns: name, price."));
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

            var priceText = Get("price");
            if (!ProductText.TryParsePrice(priceText, out var price))
                rowErrors.Add($"price '{priceText}' is not a valid number");

            var variants = ProductText.ParseVariants(Get("sizes"), out var variantErrors);
            rowErrors.AddRange(variantErrors);

            var stockText = Get("stock");
            if (!ProductText.TryParseStock(stockText, out var stock))
                rowErrors.Add($"stock '{stockText}' is not recognised (use in_stock / low / out)");

            var activeText = Get("active");
            if (!ProductText.TryParseBool(activeText, defaultValue: true, out var isActive))
                rowErrors.Add($"active '{activeText}' is not recognised (use yes / no)");

            var description = Get("description")?.Trim();
            if (description?.Length > 2000) rowErrors.Add("description is longer than 2000 characters");

            if (rowErrors.Count > 0)
            {
                errors.Add(new ImportError(line, string.Join("; ", rowErrors)));
                continue;
            }

            rows.Add(new ProductImportRow(
                line, name, ProductText.ParseList(Get("aliases")), price, variants, stock,
                string.IsNullOrWhiteSpace(description) ? null : description, isActive));
        }

        if (rows.Count == 0 && errors.Count == 0)
            errors.Add(new ImportError(2, "There are no products below the header row."));

        return new ImportPreview(rows, errors);
    }

    /// <summary>Shob row ek SaveChanges-e: hoy shob import hobe, na hole kichui na.</summary>
    public async Task<ImportOutcome> ImportAsync(IReadOnlyList<ProductImportRow> rows, CancellationToken ct = default)
    {
        await using var db = dbFactory.CreateDbContext();
        var existing = (await db.Products.ToListAsync(ct))
            .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);

        var now = clock.GetUtcNow();
        int created = 0, updated = 0;

        foreach (var row in rows)
        {
            if (!existing.TryGetValue(row.Name, out var p))
            {
                p = new Product { CreatedAt = now };
                db.Products.Add(p);
                existing[row.Name] = p;
                created++;
            }
            else
            {
                updated++;
            }

            p.Name = row.Name;
            p.Aliases = row.Aliases;
            p.Price = row.Price;
            p.Variants = row.Variants;
            p.StockStatus = row.StockStatus;
            p.Description = row.Description;
            p.IsActive = row.IsActive;
            p.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        return new ImportOutcome(created, updated);
    }
}
