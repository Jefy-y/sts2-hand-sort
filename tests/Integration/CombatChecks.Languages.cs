using Godot;
using HandSort;
using MegaCrit.Sts2.Core.Localization;

internal sealed partial class CombatChecks
{
    private async Task CheckRestart()
    {
        var korean = ModText.For("kor");
        var rule = _ui.GetNode<Button>("HandSort/Rule");
        Check(_toggle.ButtonPressed && _toggle.Text == korean.SortOn && rule.Text == korean.Energy &&
            rule.GetNode<Label>("Extra").Text == "+1" && Covers(_toggle.GetThemeFont("font"), korean.SortOn),
            "localized preferences on restart");
        Expect(_bash, _defend, _inflame);
        Check(SortPreferences.Load() == RestartPreferences, "rules, groups or direction lost on restart");
        Check(_ui.GetNode<CheckBox>("HandSort/Menu/Picker/BlockWhileSorting").ButtonPressed, "lost the play guard on restart");
        Configure("BlockWhileSorting", "Energy/Direction");
        Expect(_inflame, _defend, _bash);
        await CheckKeywordOrder();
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
        var toggleRect = _toggle.GetGlobalRect();
        var ruleRect = rule.GetGlobalRect();
        var preferences = SortPreferences.Load();
        var languages = LocManager.Languages.Where(code => code != "eng").Append("eng").ToArray();
        foreach (var language in languages)
        {
            var picker = OpenPicker();
            LocManager.Instance.SetLanguage(language);
            await Frames(2);
            var text = ModText.For(language);
            Check(language == "eng" || text != ModText.For("eng"), $"missing translation for {language}");
            Check(_toggle.ButtonPressed && _toggle.Text == text.SortOn && rule.Text == text.Energy,
                $"active state not translated for {language}, got {_toggle.Text} / {rule.Text}");
            Check(picker.GetNode<Button>("Energy/Handle").HasFocus(), $"open menu lost focus in {language}");
            Check(picker.GetNode<Label>("Title").Text == text.SortBy, $"menu heading in {language}");
            Check(picker.GetNode<Button>("Close").AccessibilityName == text.Close &&
                rule.AccessibilityName.Contains(text.Ascending), $"missing button names in {language}");
            Check(SortPreferences.Load() == preferences, $"language change altered preferences in {language}");
            Expect(_inflame, _defend, _bash);
            Caption(_toggle, text.SortOn);
            Caption(rule, text.Energy);
            Caption(picker.GetNode<CheckBox>("BlockWhileSorting"), text.BlockWhileSorting);
            foreach (var key in new[] { SortRule.Type, SortRule.Rarity, SortRule.Keywords })
                Caption(picker.GetNode<Button>($"Add{key}"), text.RuleName(key));
            CheckLabels(picker, language);
            Check(rule.TooltipText.Length == 0 && _toggle.TooltipText.Length == 0 &&
                picker.FindChildren("*", "Control", owned: false).OfType<Control>().All(c => c.TooltipText.Length == 0),
                $"hover text in {language}");

            Click(picker, "Close");
            Configure("AddKeywords");
            Caption(rule, text.Energy);
            Choose(SortRule.Rarity);
            Caption(rule, text.Rarity);
            Configure("AddType", "AddKeywords", "AddEnergy");
            Caption(rule, text.Rarity);
            Choose(SortRule.Keywords);
            Caption(rule, KeywordText.For(language).CompactName);
            await Frames(1);
            Check(rule.GetGlobalRect() == ruleRect && _toggle.GetGlobalRect() == toggleRect,
                $"Keywords moved the buttons in {language}");
            Choose(SortRule.Type);
            Toggle();
            Check(!_toggle.ButtonPressed, $"could not disable sorting in {language}");
            Caption(_toggle, text.SortOff);
            Caption(rule, text.Type);
            Check(_toggle.GetGlobalRect() == toggleRect && rule.GetGlobalRect() == ruleRect,
                $"changing language moved a button in {language}");
            Expect(_defend, _bash, _inflame);
            Choose(SortRule.Energy);
            Toggle();
        }

        Configure("AddKeywords", "Keywords/Handle", "Energy/Handle", "AddRarity", "AddType");
        await CheckKeywordLanguages(languages, rule);
        Choose(SortRule.Energy);
        Check(SortPreferences.Load() == preferences, "language checks changed preferences");
        GD.Print($"Hand Sort verified captions, counts and focus in {languages.Length} game locales.");
    }

    private async Task CheckKeywordLanguages(string[] languages, Button rule)
    {
        var preferences = SortPreferences.Load();
        var panel = OpenKeywordOrder();
        var done = panel.GetNode<Button>("Done");
        if (rule.GetThemeStylebox("focus") is StyleBoxTexture toolbarGlow)
            Check(done.GetThemeStylebox("focus") is StyleBoxTexture focus &&
                focus.ModulateColor.A > 0 && focus.ModulateColor.A < toolbarGlow.ModulateColor.A,
                "Done needs a visible, softer glow than the toolbar");
        foreach (string language in languages)
        {
            LocManager.Instance.SetLanguage(language);
            await Frames(2);
            var text = KeywordText.For(language);
            Caption(rule, text.CompactName);
            Check(rule.GetNode<Label>("Extra").Text == "+3" && panel.GetNode<Label>("Title").Text == text.Title &&
                panel.GetNode<Button>("Unplayable/Handle").HasFocus(), $"editor state in {language}");
            Caption(done, text.Done);
            var other = panel.GetNode<Label>("Other/Count");
            foreach (var group in preferences.Groups)
            {
                var title = panel.GetNode<Label>($"{group}/Title");
                var count = panel.GetNode<Label>($"{group}/Count");
                Check(count.HorizontalAlignment == HorizontalAlignment.Left && count.Position.X == other.Position.X &&
                    count.Position.X >= title.GetRect().End.X + 12,
                    $"{group} count needs a shared leading edge and space after the name in {language}");
                var expected = group == KeywordGroup.Other ? text.Other :
                    new LocString("card_keywords", $"{group.ToString().ToUpperInvariant()}.title").GetFormattedText();
                Check(title.Text == expected, $"wrong {group} translation in {language}");
                Check(panel.GetNode<Button>($"{group}/Handle").AccessibilityName.Contains(text.Move),
                    $"missing reorder label in {language}");
            }
            CheckLabels(panel, language);
            var marker = _hand.GetCardHolder(_bash)!.GetNode<Label>("HandSortGroup");
            Check(other.Text == text.Count(3) && marker.Text == text.Others && marker.IsVisibleInTree(),
                $"incorrect localized count or marker for Other in {language}");
            Check(SortPreferences.Load() == preferences, "language change edited keyword order");
        }
        Click(panel, "Done");
        var picker = _ui.GetNode<Control>("HandSort/Menu/Picker");
        var edit = picker.GetNode<Button>("Keywords/Edit");
        var summary = edit.GetNode<RichTextLabel>("Summary");
        foreach (string language in languages)
        {
            LocManager.Instance.SetLanguage(language);
            await Frames(2);
            var text = KeywordText.For(language);
            Check(edit.HasFocus() && edit.AccessibilityName.Contains(text.Title) &&
                preferences.Groups.All(group => edit.AccessibilityName.Contains(text.Name(group))),
                $"the shortened summary lost its full accessible name in {language}");
            var preview = summary.GetParsedText();
            Check(preview.StartsWith(text.Name(preferences.Groups[0], compact: true)) && preview.Contains('+') &&
                Covers(summary.GetThemeFont("normal_font"), preview) && summary.GetLineCount() == 1 &&
                summary.GetContentWidth() <= summary.Size.X && summary.GetContentHeight() <= summary.Size.Y,
                $"bad keyword preview in {language}: {preview}");
            CheckLabels(picker, language);
        }
        Click(picker, "Close");
    }

    private static void Caption(Button button, string expected)
    {
        var font = button.GetThemeFont("font");
        int size = button.GetThemeFontSize("font_size");
        var extent = font.GetMultilineStringSize(expected, fontSize: size);
        var style = button.GetThemeStylebox("normal");
        var padding = style.GetMinimumSize();
        if (button is CheckBox)
            padding.X += button.GetThemeIcon("checked").GetWidth() + button.GetThemeConstant("h_separation");
        Check(button.Text == expected && Covers(font, expected), $"bad caption for {button.Name}: {expected}");
        Check(extent.X + padding.X <= button.Size.X && extent.Y + padding.Y <= button.Size.Y,
            $"caption clipped for {button.Name}: {expected} at size {size} ({extent} in {button.Size})");
        if (button.ThemeTypeVariation == SortTheme.Toggle)
        {
            float sideGap = (button.Size.X - extent.X) / 2;
            Check(sideGap >= (LocManager.Instance.Language == "eng" ? 10 : 6),
                $"{expected} is too close to the angled button frame ({sideGap}px per side)");
        }
        if (button.GetNodeOrNull<Label>("Extra") is { Visible: true } extra)
        {
            float captionRight = style.ContentMarginLeft + (button.Size.X - padding.X + extent.X) / 2;
            var countFont = extra.GetThemeFont("font");
            float countWidth = countFont.GetStringSize(extra.Text, fontSize: extra.GetThemeFontSize("font_size")).X;
            float countLeft = extra.Position.X + (extra.Size.X - countWidth) / 2;
            Check(countWidth <= extra.Size.X && captionRight <= countLeft,
                $"rule count {extra.Text} does not fit beside {expected} in {LocManager.Instance.Language}");
        }
    }

    private static void CheckLabels(Control page, string language)
    {
        foreach (var label in page.FindChildren("*", "Label", owned: false).OfType<Label>().Where(l => l.IsVisibleInTree()))
        {
            var font = label.GetThemeFont("font");
            int size = label.GetThemeFontSize("font_size");
            var bounds = font.GetStringSize(label.Text, fontSize: size);
            Check(label.Text.Length > 0 && Covers(font, label.Text) && bounds.X <= label.Size.X + 1 &&
                bounds.Y <= label.Size.Y + 1, $"bad label in {language} at {size}: {label.Text} {bounds} in {label.Size}, " +
                $"missing {string.Join(" ", label.Text.Where(c => !char.IsWhiteSpace(c) && !font.HasChar(c)))}");
        }
    }

    private static bool Covers(Font font, string text) => text.All(c => char.IsWhiteSpace(c) || font.HasChar(c));
}
