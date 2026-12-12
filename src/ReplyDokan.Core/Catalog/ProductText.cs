using System.Globalization;
using System.Text;

namespace ReplyDokan.Core.Catalog;

/// <summary>Seller-er lekha text (form ba CSV) theke alias, size, dam bujha.</summary>
public static class ProductText
{
    private static readonly char[] ListSeparators = [',', '|', ';', '\n'];

    /// <summary>"kurti, কুর্তি | long kurti" -> ["kurti", "কুর্তি", "long kurti"] (duplicate/khali baad).</summary>
    public static List<string> ParseList(string? text) =>
        (text ?? string.Empty)
            .Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static string JoinList(IEnumerable<string> items) => string.Join(", ", items);

    /// <summary>
    /// Size list: "M | L | XL:950" -> M, L (base dam), XL (950). Separator: | , ;
    /// </summary>
    public static List<ProductVariant> ParseVariants(string? text, out List<string> errors)
    {
        errors = [];
        var result = new List<ProductVariant>();
        foreach (var part in ParseList(text))
        {
            var pieces = part.Split(':', 2, StringSplitOptions.TrimEntries);
            var name = pieces[0];
            if (name.Length == 0) continue;
            if (name.Length > 50) { errors.Add($"Size '{name[..20]}...' is too long (max 50 characters)"); continue; }

            decimal? price = null;
            if (pieces.Length == 2 && pieces[1].Length > 0)
            {
                if (TryParsePrice(pieces[1], out var p)) price = p;
                else { errors.Add($"Price '{pieces[1]}' for size '{name}' is not a valid number"); continue; }
            }

            if (result.Any(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase))) continue;
            result.Add(new ProductVariant { Name = name, Price = price, InStock = true });
        }
        return result;
    }

    /// <summary>
    /// "Fabric: Silk | Length: 6 yards" -> [Fabric=Silk, Length=6 yards].
    /// Separator shudhu | ba ; (value-r bhitore comma thakte pare).
    /// </summary>
    public static List<ProductDetail> ParseDetails(string? text, out List<string> errors)
    {
        errors = [];
        var result = new List<ProductDetail>();
        foreach (var part in (text ?? string.Empty).Split(['|', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pieces = part.Split(':', 2, StringSplitOptions.TrimEntries);
            if (pieces.Length < 2 || pieces[0].Length == 0 || pieces[1].Length == 0)
            {
                errors.Add($"detail '{part}' should look like 'Name: Value'");
                continue;
            }
            if (result.Any(d => string.Equals(d.Name, pieces[0], StringComparison.OrdinalIgnoreCase))) continue;
            result.Add(new ProductDetail { Name = pieces[0], Value = pieces[1] });
        }
        return result;
    }

    public static string FormatVariants(IEnumerable<ProductVariant> variants) =>
        string.Join(" | ", variants.Select(v => v.Price is decimal p ? $"{v.Name}:{p.ToString("0.##", CultureInfo.InvariantCulture)}" : v.Name));

    /// <summary>"৳1,250", "850 tk", "৮৫০" -> 1250 / 850 / 850. Negative ba khali hole false.</summary>
    public static bool TryParsePrice(string? text, out decimal price)
    {
        price = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var sb = new StringBuilder();
        foreach (var ch in text)
        {
            if (ch is >= '০' and <= '৯') sb.Append((char)('0' + (ch - '০'))); // Bangla digit
            else if (char.IsAsciiDigit(ch) || ch == '.') sb.Append(ch);
            else if (ch == '-') return false;
            // baki (৳, tk, comma, space) ignore
        }

        return sb.Length > 0
            && decimal.TryParse(sb.ToString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out price)
            && price >= 0
            && price <= 10_000_000;
    }

    public static bool TryParseStock(string? text, out StockStatus status)
    {
        status = StockStatus.InStock;
        var t = (text ?? string.Empty).Trim().ToLowerInvariant().Replace(" ", "_").Replace("-", "_");
        switch (t)
        {
            case "": case "in": case "in_stock": case "instock": case "yes": case "ache": case "available":
                status = StockStatus.InStock; return true;
            case "low": case "low_stock": case "kom": case "few":
                status = StockStatus.LowStock; return true;
            case "out": case "out_of_stock": case "stockout": case "sold_out": case "no": case "nai":
                status = StockStatus.OutOfStock; return true;
            default:
                return false;
        }
    }

    public static bool TryParseBool(string? text, bool defaultValue, out bool value)
    {
        var t = (text ?? string.Empty).Trim().ToLowerInvariant();
        switch (t)
        {
            case "": value = defaultValue; return true;
            case "1": case "yes": case "y": case "true": case "ha": case "haan": case "active": value = true; return true;
            case "0": case "no": case "n": case "false": case "na": case "inactive": value = false; return true;
            default: value = defaultValue; return false;
        }
    }
}
