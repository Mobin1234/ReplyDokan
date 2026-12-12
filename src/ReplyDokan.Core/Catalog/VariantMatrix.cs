namespace ReplyDokan.Core.Catalog;

/// <summary>
/// Option theke variant list banay (shob combination). Ager variant-er dam/stock/SKU
/// same combination-e thakle rakhe, jate option-e notun value jog korle purono dam harye na jay.
/// </summary>
public static class VariantMatrix
{
    public static List<ProductOption> Normalize(IEnumerable<ProductOption> options) =>
        options
            .Select(o => new ProductOption
            {
                Name = (o.Name ?? string.Empty).Trim(),
                Values = (o.Values ?? []).Select(v => (v ?? string.Empty).Trim()).Where(v => v.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            })
            .Where(o => o.Name.Length > 0 && o.Values.Count > 0)
            .GroupBy(o => o.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProductOption
            {
                Name = g.First().Name,
                Values = g.SelectMany(o => o.Values).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            })
            .ToList();

    public static int CountCombinations(IReadOnlyList<ProductOption> options) =>
        options.Count == 0 ? 0 : options.Aggregate(1, (acc, o) => acc * Math.Max(1, o.Values.Count));

    public static List<ProductVariant> Build(IReadOnlyList<ProductOption> options, IEnumerable<ProductVariant> existing)
    {
        if (options.Count == 0) return [];

        var previous = existing.ToList();
        var combos = new List<List<VariantSelection>> { new() };
        foreach (var option in options)
        {
            combos = combos
                .SelectMany(c => option.Values.Select(v => new List<VariantSelection>(c) { new() { Option = option.Name, Value = v } }))
                .ToList();
        }

        return combos.Select(selections =>
        {
            var match = previous.FirstOrDefault(p => SameSelections(p.Selections, selections))
                        // Ager variant-e option kom chilo (jemon shudhu Size chilo, ekhon Color jog holo): subset match-e dam rakho
                        ?? previous.FirstOrDefault(p => p.Selections.Count > 0 && IsSubset(p.Selections, selections));
            return new ProductVariant
            {
                Name = NameFor(selections),
                Selections = selections,
                Price = match?.Price,
                InStock = match?.InStock ?? true,
                Sku = match is not null && SameSelections(match.Selections, selections) ? match.Sku : null,
            };
        }).ToList();
    }

    public static string NameFor(IEnumerable<VariantSelection> selections) =>
        string.Join(" / ", selections.Select(s => s.Value));

    private static bool SameSelections(List<VariantSelection> a, List<VariantSelection> b) =>
        a.Count == b.Count && IsSubset(a, b);

    private static bool IsSubset(List<VariantSelection> small, List<VariantSelection> big) =>
        small.All(s => big.Any(x =>
            string.Equals(x.Option, s.Option, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Value, s.Value, StringComparison.OrdinalIgnoreCase)));
}
