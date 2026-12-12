namespace ReplyDokan.Web.Components.Catalog;

public enum CatalogSelectionKind
{
    All,
    Uncategorized,
    Category,
}

/// <summary>Tree-te ki select kora: shob product, uncategorized, na nirdishto category.</summary>
public sealed record CatalogSelection(CatalogSelectionKind Kind, int? CategoryId)
{
    public static readonly CatalogSelection AllProducts = new(CatalogSelectionKind.All, null);
    public static readonly CatalogSelection UncategorizedProducts = new(CatalogSelectionKind.Uncategorized, null);

    public static CatalogSelection ForCategory(int id) => new(CatalogSelectionKind.Category, id);
}
