using Godot;

namespace HandSort;

internal sealed class SortPicker : SortPage
{
    private static readonly SortRule[] Options = [SortRule.Keywords, SortRule.Energy, SortRule.Type, SortRule.Rarity];
    private readonly Dictionary<SortRule, OrderRow> _rows = [];
    private readonly Button _edit;
    private readonly Label _summary;
    private readonly CheckBox _blockPlay;
    private SortPreferences _preferences;
    private ModText _text = ModText.For(null);
    private KeywordText _keywords = KeywordText.For(null);

    internal SortPicker(Control menu, Action<Button, Action> bind, Action<SortPreferences> apply, Action edit, Action close)
        : base(menu, "Picker", bind, close)
    {
        foreach (var rule in Options)
        {
            var row = AddItem(rule.ToString(), rule == SortRule.Keywords ? 81 : 50,
                index => apply(_preferences.Move(rule, index)),
                () => apply(_preferences.Add(rule)), () => apply(_preferences.Remove(rule)));
            _rows.Add(rule, row);
            row.Add!.Draw += () => SortGlyphs.Rule(row.Add, rule, new(78, 23));
            if (rule == SortRule.Keywords) continue;

            row.Body.Draw += () => SortGlyphs.Rule(row.Body, rule, new(81, 25));
            Caption(row.Body, "Title", 102, 0, Inner - 198, 50);
            var direction = AddButton(row.Body, "Direction", Inner - 92, 2, 44, 46, () => apply(_preferences.Flip(rule)));
            direction.Draw += () =>
                SortGlyphs.Arrow(direction, direction.Size / 2, _preferences.IsDescending(rule), SortGlyphs.Mint);
            row.Action = direction;
        }

        var keywords = _rows[SortRule.Keywords];
        _edit = AddButton(keywords.Body, "Edit", 2, 2, Inner - 4, 77, edit);
        // The pencil and summary form one target. The handle and × sit above it.
        keywords.Body.MoveChild(_edit, 0);
        keywords.Action = _edit;
        _edit.Draw += () =>
        {
            SortGlyphs.Rule(_edit, SortRule.Keywords, new(79, 23));
            SortGlyphs.Pencil(_edit);
        };
        Caption(_edit, "Title", 100, 0, Inner - 198, 46);
        _summary = Caption(_edit, "Summary", 13, 44, Inner - 30, 28);
        _summary.AddThemeColorOverride("font_color", SortGlyphs.Mint);

        _blockPlay = new CheckBox { Name = "BlockWhileSorting", Size = new(Inner, 44), ClipText = true };
        Frame.AddChild(_blockPlay);
        Bind(_blockPlay, () => apply(_preferences with { BlockWhileSorting = !_preferences.BlockWhileSorting }));
        SortButtonStyle.Apply(_blockPlay, 12, 8, quiet: true);
        _blockPlay.AddThemeConstantOverride("h_separation", 10);
        _blockPlay.Draw += () =>
        {
            if (!_blockPlay.ButtonPressed)
                _blockPlay.DrawRect(new Rect2(12, 14, 16, 16), SortGlyphs.Muted, false, 1.5f, true);
        };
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
            SortButtonStyle.SetCaption(title.GetNode<Label>("Title"), name, 21);
        }
        SortButtonStyle.SetCaption(_blockPlay, text.BlockWhileSorting, 19);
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
        var font = _summary.GetThemeFont("font");
        string separator = font.HasChar('›') ? " › " : " > ";
        int shown = names.Length > 4 ? 3 : names.Length;
        while (true)
        {
            string summary = string.Join(separator, names.Take(shown));
            if (shown < names.Length) summary += $"{separator}+{names.Length - shown}";
            if (shown == 1 || font.GetStringSize(summary, fontSize: 15).X <= _summary.Size.X)
            {
                SortButtonStyle.SetCaption(_summary, summary, 17);
                break;
            }
            shown--;
        }
    }
}
