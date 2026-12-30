using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HandSort;

// Created only when the player opens the Keywords pencil.
internal sealed class KeywordPanel : SortPage, IDisposable
{
    private readonly Dictionary<KeywordGroup, OrderRow> _rows = [];
    private readonly Dictionary<KeywordGroup, Label> _counts = [];
    private readonly Button _done;
    private readonly KeywordPreview _preview;
    private SortPreferences _preferences;
    private KeywordText _text = KeywordText.For(null);

    internal KeywordPanel(Control menu, NCombatUi ui, Action<Button, Action> bind,
        Action<SortPreferences> apply, Action done, Action close) : base(menu, "KeywordOrder", bind, close, done)
    {
        _preview = new KeywordPreview(ui);
        Frame.VisibilityChanged += () => RefreshPreview();
        foreach (var group in Enum.GetValues<KeywordGroup>())
        {
            bool other = group == KeywordGroup.Other;
            var row = AddItem(group.ToString(), 46, index => apply(_preferences.Move(group, index)),
                other ? null : () => apply(_preferences.Add(group)),
                other ? null : () => apply(_preferences.Remove(group)));
            _rows.Add(group, row);
            row.Body.Draw += () => SortGlyphs.Diamond(row.Body, new(79, 23), SortGlyphs.GroupColor(_preferences, group));
            row.Body.MouseEntered += () => _preview.Highlight(group);
            row.Body.MouseExited += () => _preview.Highlight(null);
            Caption(row.Body, "Title", 94, 0, Inner - 250, 46);
            var count = Caption(row.Body, "Count", Inner - 152, 0, 94, 46);
            count.HorizontalAlignment = HorizontalAlignment.Right;
            count.AddThemeColorOverride("font_color", SortGlyphs.Muted);
            _counts.Add(group, count);
        }
        _done = AddButton(Frame, "Done", 18, 0, Inner, 44, done);
        SortButtonStyle.Apply(_done, primary: true);
    }

    internal void Show(SortPreferences preferences)
    {
        Update(preferences);
        Frame.Show();
        _rows[preferences.Groups[0]].Handle.GrabFocus();
    }

    internal void Update(SortPreferences preferences)
    {
        _preferences = preferences;
        Layout(preferences.Groups.Select(group => _rows[group]).ToArray(), _done);
        foreach (var group in preferences.Groups) _rows[group].Body.QueueRedraw();
        _preview.Highlight(null);
    }

    internal void RefreshLanguage(KeywordText text)
    {
        _text = text;
        SetTitle(text.Title, text);
        foreach (var (key, row) in _rows)
        {
            string name = text.Name(key);
            row.SetName(text, name, 18);
            SortButtonStyle.SetCaption(row.Body.GetNode<Label>("Title"), name, 19);
        }
        SortButtonStyle.SetCaption(_done, text.Done, 20);
        RefreshPreview();
    }

    // Opening the editor or changing language needs fresh captions even without a hand layout.
    internal void RefreshPreview(HandView? view = null)
    {
        if (!Frame.IsVisibleInTree())
        {
            _preview.Hide();
            return;
        }

        _preview.Refresh(_preferences, _text, Frame.GetThemeFont("font", "Label"), view);
        foreach (var group in _preferences.Groups)
        {
            var label = _counts[group];
            string caption = _text.Count(_preview.Count(group));
            if (view == null || label.Text != caption) SortButtonStyle.SetCaption(label, caption, 16);
        }
    }

    public void Dispose() => _preview.Dispose();
}
