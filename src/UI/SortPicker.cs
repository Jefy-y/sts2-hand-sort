using Godot;
using MegaCrit.Sts2.Core.Runs;

namespace HandSort;

internal sealed class SortPicker : SortPage
{
    internal const int TitleLeft = 102;
    private const int SummaryLeft = 46, IconX = 81, TitleWidth = Inner - TitleLeft - 96;
    private static readonly SortRule[] Options = [SortRule.Keywords, SortRule.Energy, SortRule.Type, SortRule.Rarity];
    private readonly Dictionary<SortRule, OrderRow> _rows = [];
    private readonly Button _edit;
    private readonly RichTextLabel _summary = new()
    {
        Name = "Summary",
        Position = new(SummaryLeft - 2, 44),
        Size = new(Inner - SummaryLeft - 15, 28),
        VerticalAlignment = VerticalAlignment.Center,
        AutowrapMode = TextServer.AutowrapMode.Off,
        ScrollActive = false,
        MouseFilter = Control.MouseFilterEnum.Ignore
    };
    private readonly CheckBox _blockPlay;
    private SortPreferences _preferences;
    private ModText _text = ModText.For(null);
    private KeywordText _keywords = KeywordText.For(null);

    internal SortPicker(Control menu, Action<Button, Action> bind, Action<SortPreferences> apply, Action edit, Action close)
        : base(menu, "Picker", bind, close)
    {
        var arrow = SortTheme.Texture("res://images/packed/common_ui/sort_descending.png");
        var energyPrefix = RunManager.Instance.GetLocalCharacterEnergyIconPrefix();
        foreach (var rule in Options)
        {
            var row = AddItem(rule.ToString(), rule == SortRule.Keywords ? 81 : 50,
                index => apply(_preferences.Move(rule, index)),
                () => apply(_preferences.Add(rule)), () => apply(_preferences.Remove(rule)));
            _rows.Add(rule, row);
            var icon = SortTheme.RuleIcon(rule, energyPrefix);
            AddIcon(row.Add!, icon, 23);
            AddIcon(row.Body, icon, 25);
            if (rule == SortRule.Keywords) continue;

            Caption(row.Body, "Title", TitleLeft, 0, TitleWidth, 50);
            var direction = AddButton(row.Body, "Direction", Inner - 92, 2, 44, 46, () => apply(_preferences.Flip(rule)));
            direction.Draw += () => SortGlyphs.Direction(direction, arrow, _preferences.IsDescending(rule));
            row.Action = direction;
        }

        var keywords = _rows[SortRule.Keywords];
        _edit = AddButton(keywords.Body, "Edit", 2, 2, Inner - 4, 77, edit);
        // The pencil and summary form one target. The handle and × sit above it.
        keywords.Body.MoveChild(_edit, 0);
        keywords.Action = _edit;
        _edit.Draw += () => SortGlyphs.Pencil(_edit);
        Caption(_edit, "Title", TitleLeft - 2, 0, TitleWidth, 46);
        _edit.AddChild(_summary);

        _blockPlay = new CheckBox { Name = "BlockWhileSorting", Size = new(Inner, 44), ClipText = true };
        Frame.AddChild(_blockPlay);
        Bind(_blockPlay, () => apply(_preferences with { BlockWhileSorting = !_preferences.BlockWhileSorting }));
        _blockPlay.AddThemeConstantOverride("h_separation", 15);
        var ticked = SortTheme.Texture("res://images/packed/common_ui/checkbox_ticked.png");
        var empty = SortTheme.Texture("res://images/packed/common_ui/checkbox_unticked.png");
        if (ticked != null && empty != null)
        {
            _blockPlay.AddThemeColorOverride("checkbox_checked_color", Colors.Transparent);
            _blockPlay.AddThemeColorOverride("checkbox_unchecked_color", Colors.Transparent);
            _blockPlay.Draw += () => _blockPlay.DrawTextureRect(
                _blockPlay.ButtonPressed ? ticked : empty, new Rect2(6, 8, 28, 28), false);
        }
    }

    private static void AddIcon(Control parent, Texture2D? texture, int centerY)
    {
        if (texture == null) return;
        const int size = 22;
        parent.AddChild(new TextureRect
        {
            Name = "Icon",
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new(IconX - size / 2, centerY - size / 2),
            Size = new(size, size),
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
    }

    internal void Show(bool fromEditor)
    {
        _blockPlay.SetPressedNoSignal(_preferences.BlockWhileSorting);
        Frame.Show();
        (fromEditor ? _edit : _rows[_preferences.Rules[0]].Handle).GrabFocus();
    }

    internal void Update(SortPreferences preferences)
    {
        if (_preferences.Enabled != preferences.Enabled) CancelMove();
        bool layout = _preferences.Rules != preferences.Rules || !_rows[preferences.Rules[0]].Body.Visible;
        bool summary = _preferences.Groups != preferences.Groups;
        _preferences = preferences;
        _blockPlay.SetPressedNoSignal(preferences.BlockWhileSorting);
        if (layout) Layout(preferences.Rules.Select(key => _rows[key]).ToArray(), _blockPlay);
        if (summary) RefreshSummary();
        RefreshDirections();
    }

    internal void RefreshLanguage(ModText text, KeywordText keywords)
    {
        _text = text;
        _keywords = keywords;
        SetTitle(text.SortBy, keywords);
        foreach (var (key, row) in _rows)
        {
            var name = text.RuleName(key);
            row.SetName(keywords, name, 20);
            var title = key == SortRule.Keywords ? _edit : (Control)row.Body;
            SortCaption.Set(title.GetNode<Label>("Title"), name, 21);
        }
        SortCaption.Set(_blockPlay, text.BlockWhileSorting, 19);
        RefreshSummary();
        RefreshDirections();
    }

    private void RefreshDirections()
    {
        foreach (var (key, row) in _rows)
        {
            if (key == SortRule.Keywords) continue;
            var direction = _preferences.IsDescending(key) ? _text.Descending : _text.Ascending;
            row.Action!.AccessibilityName = $"{_text.RuleName(key)} {direction}";
            row.Action.QueueRedraw();
        }
    }

    private void RefreshSummary()
    {
        var groups = _preferences.Groups;
        _edit.AccessibilityName = $"{_keywords.Title}. " + string.Join(", ", groups.Select(g => _keywords.Name(g)));
        string[] names = groups.Select(g => _keywords.Name(g, compact: true)).ToArray();
        var font = _summary.GetThemeFont("normal_font");
        string separator = font.HasChar('›') ? " › " : " > ";
        int shown = names.Length > 4 ? 3 : names.Length;
        string summary, suffix;
        while (true)
        {
            suffix = shown < names.Length ? $"{separator}+{names.Length - shown}" : "";
            summary = string.Join(separator, names.Take(shown)) + suffix;
            if (shown == 1 || font.GetStringSize(summary, fontSize: 15).X <= _summary.Size.X) break;
            shown--;
        }

        _summary.Clear();
        _summary.AddThemeFontSizeOverride("normal_font_size", SortCaption.FitSize(font, summary, _summary.Size, 17));
        for (int i = 0; i < shown; i++)
        {
            if (i > 0) _summary.AddText(separator);
            _summary.PushColor(SortGlyphs.GroupColor(_preferences, groups[i]));
            _summary.AddText(names[i]);
            _summary.Pop();
        }
        if (suffix.Length > 0) _summary.AddText(suffix);
    }
}
