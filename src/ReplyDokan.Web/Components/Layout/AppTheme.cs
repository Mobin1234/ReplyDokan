using MudBlazor;

namespace ReplyDokan.Web.Components.Layout;

public static class AppTheme
{
    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#0F766E",        // teal: brand
            Secondary = "#F59E0B",      // amber: highlight (order, taka)
            AppbarBackground = "#FFFFFF",
            AppbarText = "#1F2937",
            Background = "#F7F7F5",
            DrawerBackground = "#FFFFFF",
            DrawerText = "#374151",
            DrawerIcon = "#6B7280",
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "8px",
        },
    };
}
