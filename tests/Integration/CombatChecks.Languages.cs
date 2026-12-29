using Godot;
using HandSort;
using MegaCrit.Sts2.Core.Localization;

internal sealed partial class CombatChecks
{
    private async Task CheckRestart()
    {
        // The previous process quit with Energy on. This one starts in Korean.
        var korean = ModText.For("kor");
        var rule = _ui.GetNode<Button>("HandSort/Rule");
        Check(_toggle.ButtonPressed && _toggle.Text == korean.SortOn && rule.Text == korean.Energy &&
            Covers(_toggle.GetThemeFont("font"), korean.SortOn), "localized preferences on restart");
        Expect(_inflame, _defend, _bash);
        Toggle();
        LocManager.Instance.SetLanguage("tur");
        await Frames(2);
        var turkish = ModText.For("tur");
        Check(!_toggle.ButtonPressed && _toggle.Text == turkish.SortOff && rule.Text == turkish.Energy &&
            Covers(_toggle.GetThemeFont("font"), turkish.SortOff), "switching from Korean with sorting off");
        Expect(_defend, _bash, _inflame);
    }

    private async Task CheckLanguages()
    {
        var rule = _ui.GetNode<Button>("HandSort/Rule");
        var type = _ui.GetNode<Button>("HandSort/Menu/Type");
        var energy = _ui.GetNode<Button>("HandSort/Menu/Energy");
        var toggleRect = _toggle.GetGlobalRect();
        var ruleRect = rule.GetGlobalRect();
        var preferences = SortPreferences.Load();
        foreach (var language in LocManager.Languages.Where(code => code != "eng").Append("eng"))
        {
            rule.EmitSignal(BaseButton.SignalName.Pressed);
            LocManager.Instance.SetLanguage(language);
            await Frames(2);
            var text = ModText.For(language);
            Check(language == "eng" || text != ModText.For("eng"), $"missing translation for {language}");
            Check(_toggle.ButtonPressed && _toggle.Text == text.SortOn && rule.Text == text.Energy,
                $"active state not translated for {language}, got {_toggle.Text} / {rule.Text}");
            Check(energy.HasFocus() && energy.IsVisibleInTree(), $"open menu lost focus in {language}");
            Check(rule.Icon != null && rule.Icon.GetWidth() > 0, $"missing dropdown icon in {language}");
            Check(SortPreferences.Load() == preferences, $"language change altered preferences in {language}");
            Expect(_inflame, _defend, _bash);
            Caption(_toggle, text.SortOn);
            Caption(rule, text.Energy);
            Caption(type, text.Type);
            Caption(energy, text.Energy);
            Tip(_toggle, text.RestoreTip);
            Tip(rule, text.RuleTip);

            type.EmitSignal(BaseButton.SignalName.Pressed);
            Toggle();
            Check(!_toggle.ButtonPressed, $"could not disable sorting in {language}");
            Caption(_toggle, text.SortOff);
            Caption(rule, text.Type);
            Tip(_toggle, text.SortTip);
            Check(_toggle.GetGlobalRect() == toggleRect && rule.GetGlobalRect() == ruleRect,
                $"changing language moved a button in {language}");
            Expect(_defend, _bash, _inflame);
            Choose("Energy");
            Toggle();

            void Caption(Button button, string expected)
            {
                var font = button.GetThemeFont("font");
                int size = button.GetThemeFontSize("font_size");
                var extent = font.GetStringSize(expected, fontSize: size);
                var padding = button.GetThemeStylebox("normal").GetMinimumSize();
                int icon = button.Icon == null ? 0 : button.Icon.GetWidth() + button.GetThemeConstant("h_separation");
                Check(button.Text == expected && Covers(font, expected), $"bad caption in {language}: {expected}");
                Check(extent.X + icon + padding.X <= button.Size.X && extent.Y + padding.Y <= button.Size.Y,
                    $"caption clipped in {language}: {expected} at size {size}");
            }

            void Tip(Button button, string expected) =>
                Check(button.TooltipText == expected && Covers(button.GetThemeFont("font", "TooltipLabel"), expected),
                    $"bad tooltip in {language}: {expected}");
        }
        GD.Print($"Hand Sort verified captions, tooltips and focus in {LocManager.Languages.Count} game locales.");
    }

    private static bool Covers(Font font, string text) => text.All(c => char.IsWhiteSpace(c) || font.HasChar(c));
}
