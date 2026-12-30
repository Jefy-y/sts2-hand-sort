using Godot;
using MegaCrit.Sts2.Core.Localization.Fonts;

namespace HandSort;

internal static class SortButtonStyle
{
    // The end-turn label can already be using a font specific to the initial language.
    internal static Font BaseFont(Label? label, string? language) =>
        label == null || FontManager.NeedsFontSubstitution(language ?? "eng")
            ? ThemeDB.FallbackFont : label.GetThemeFont("font");

    internal static Theme ThemeFor(string language, Font baseFont)
    {
        var theme = new Theme();
        var font = FontManager.GetSubstituteFont(language, FontType.Bold) ?? baseFont;
        theme.SetFont("font", "Button", font);
        theme.SetFont("font", "Label", font);
        return theme;
    }

    internal static void Apply(Button button, int left = 4, int right = 4, bool quiet = false,
        bool primary = false)
    {
        var ivory = SortGlyphs.Ivory;
        button.AddThemeColorOverride("font_color", ivory);
        button.AddThemeColorOverride("font_hover_color", ivory);
        button.AddThemeColorOverride("font_pressed_color", ivory);
        button.AddThemeColorOverride("font_hover_pressed_color", ivory);
        button.AddThemeStyleboxOverride("focus", Style("00000000", "ffea9f"));
        if (quiet)
        {
            Box("normal", "00000000", "00000000");
            Box("disabled", "00000000", "00000000");
            Box("hover", "2c485e", "526f83");
        }
        else
        {
            if (primary) Box("normal", "146250", "efd084");
            else Box("normal", "23364a", "ad9060");
            Box("disabled", "1e2530", "515463");
            Box("hover", primary ? "187963" : "34566b", "ffd884");
        }
        if (!button.ToggleMode)
        {
            Box("pressed", "132230", "efbe63");
            return;
        }

        var (fill, edge) = quiet ? ("19504e", "58998b") : ("146250", "efd084");
        Box("pressed", fill, edge);
        Box("hover_pressed", fill, "a9daca");

        void Box(string state, string fill, string edge)
        {
            var box = Style(fill, edge, quiet ? 1 : 2);
            box.ContentMarginLeft = left;
            box.ContentMarginRight = right;
            button.AddThemeStyleboxOverride(state, box);
        }
    }

    internal static void SetCaption(Button button, string text, int size = 19)
    {
        var padding = button.GetThemeStylebox("normal").GetMinimumSize();
        if (button is CheckBox)
            padding.X += button.GetThemeIcon("checked").GetWidth() + button.GetThemeConstant("h_separation");
        FitCaption(button, text, button.Size - padding - new Vector2(1, 0), size);
        button.Text = text;
    }

    internal static void SetCaption(Label label, string text, int size = 19)
    {
        FitCaption(label, text, label.Size, size);
        label.Text = text;
    }

    private static void FitCaption(Control control, string text, Vector2 available, int size)
    {
        var font = control.GetThemeFont("font");
        while (size > 12)
        {
            var extent = font.GetMultilineStringSize(text, fontSize: size);
            if (extent.X <= available.X && extent.Y <= available.Y) break;
            size--;
        }
        control.AddThemeFontSizeOverride("font_size", size);
    }

    internal static StyleBoxFlat Style(string fill, string edge, int border = 2, int radius = 7)
    {
        var style = new StyleBoxFlat { BgColor = new Color(fill), BorderColor = new Color(edge) };
        style.SetBorderWidthAll(border);
        style.SetCornerRadiusAll(radius);
        return style;
    }
}
