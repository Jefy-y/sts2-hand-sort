using Godot;
using MegaCrit.Sts2.Core.Localization.Fonts;

namespace HandSort;

internal static class SortCaption
{
    // The end-turn label can already be using a font specific to the initial language.
    internal static Font BaseFont(Label? label, string? language) =>
        label == null || FontManager.NeedsFontSubstitution(language ?? "eng")
            ? ThemeDB.FallbackFont : label.GetThemeFont("font");

    internal static Font ForLanguage(string language, Font baseFont) =>
        FontManager.GetSubstituteFont(language, FontType.Bold) ?? baseFont;

    internal static void Set(Button button, string text, int size = 19, int inset = 0)
    {
        var padding = button.GetThemeStylebox("normal").GetMinimumSize();
        if (button is CheckBox)
            padding.X += button.GetThemeIcon("checked").GetWidth() + button.GetThemeConstant("h_separation");
        FitCaption(button, text, button.Size - padding - new Vector2(1 + 2 * inset, 0), size);
        button.Text = text;
    }

    internal static void Set(Label label, string text, int size = 19)
    {
        FitCaption(label, text, label.Size, size);
        label.Text = text;
    }

    private static void FitCaption(Control control, string text, Vector2 available, int size) =>
        control.AddThemeFontSizeOverride("font_size", FitSize(control.GetThemeFont("font"), text, available, size));

    internal static int FitSize(Font font, string text, Vector2 available, int size)
    {
        while (size > 12)
        {
            var extent = font.GetMultilineStringSize(text, fontSize: size);
            if (extent.X <= available.X && extent.Y <= available.Y) break;
            size--;
        }
        return size;
    }
}
