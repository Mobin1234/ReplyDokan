using System.Text;

namespace ReplyDokan.Core.Common;

/// <summary>
/// Chhoto RFC 4180 CSV reader: quote ("..."), quote-er bhitore comma/newline, "" escape.
/// Delimiter: header line-e ',' na ';' beshi ache dekhe thik kore (Excel locale onujayi ';' dite pare).
/// </summary>
public static class CsvParser
{
    public sealed record CsvRow(int Line, IReadOnlyList<string> Fields);

    public static IEnumerable<CsvRow> Read(TextReader reader)
    {
        var text = reader.ReadToEnd();
        if (text.Length > 0 && text[0] == '﻿') text = text[1..]; // BOM

        var delimiter = DetectDelimiter(text);
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var line = 1;
        var rowStartLine = 1;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else
                {
                    if (c == '\n') line++;
                    field.Append(c);
                }
                continue;
            }

            if (c == '"' && field.Length == 0) { inQuotes = true; }
            else if (c == delimiter) { fields.Add(field.ToString()); field.Clear(); }
            else if (c == '\r') { /* \r\n-er \n e row shesh */ }
            else if (c == '\n')
            {
                fields.Add(field.ToString()); field.Clear();
                if (!IsBlank(fields)) yield return new CsvRow(rowStartLine, fields.ToArray());
                fields.Clear();
                line++;
                rowStartLine = line;
            }
            else field.Append(c);
        }

        fields.Add(field.ToString());
        if (!IsBlank(fields)) yield return new CsvRow(rowStartLine, fields.ToArray());
    }

    private static char DetectDelimiter(string text)
    {
        var end = text.IndexOf('\n');
        var header = end < 0 ? text : text[..end];
        return header.Count(ch => ch == ';') > header.Count(ch => ch == ',') ? ';' : ',';
    }

    private static bool IsBlank(List<string> fields) => fields.All(string.IsNullOrWhiteSpace);
}
