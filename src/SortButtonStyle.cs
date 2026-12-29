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
        theme.SetFont("font", "Button", FontManager.GetSubstituteFont(language, FontType.Bold) ?? baseFont);
        if (FontManager.GetSubstituteFont(language, FontType.Regular) is { } tooltipFont)
            theme.SetFont("font", "TooltipLabel", tooltipFont);
        return theme;
    }

    internal static void Apply(Button button)
    {
        button.AddThemeColorOverride("font_color", new Color("fff6e2"));
        button.AddThemeStyleboxOverride("normal", Style("23344a", "ad9060"));
        button.AddThemeStyleboxOverride("hover", Style("34566b", "ffd884"));
        button.AddThemeStyleboxOverride("disabled", Style("1e2530", "515463"));
        button.AddThemeStyleboxOverride("focus", Style("00000000", "ffea9f"));
        if (button.ToggleMode)
        {
            button.AddThemeStyleboxOverride("pressed", Style("146250", "efd084"));
            button.AddThemeStyleboxOverride("hover_pressed", Style("187963", "ffe69c"));
        }
        else button.AddThemeStyleboxOverride("pressed", Style("132230", "efbe63"));
    }

    internal static void SetCaption(Button button, string text)
    {
        var font = button.GetThemeFont("font");
        float width = button.Size.X - 9;
        if (button.Icon != null) width -= button.Icon.GetWidth() + button.GetThemeConstant("h_separation");
        int size = 19;
        while (size > 12 && font.GetStringSize(text, fontSize: size).X > width) size--;
        button.AddThemeFontSizeOverride("font_size", size);
        button.Text = text;
    }

    private static StyleBoxFlat Style(string fill, string edge)
    {
        var style = new StyleBoxFlat { BgColor = new Color(fill), BorderColor = new Color(edge) };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(7);
        return style;
    }
}
