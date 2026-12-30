using Godot;

namespace HandSort;

// Both lists grow upwards from the toolbar. Each visible line is one controller focus row.
internal abstract class SortPage
{
    protected const int Width = 430, Inner = Width - 36;
    private readonly Action<Button, Action> _bind;
    private readonly Label _title;
    private readonly Button _close;
    private readonly Button? _back;
    private readonly List<Button[]> _focus = [];
    private readonly List<OrderRow> _items = [];
    private readonly RowReorder _reorder;
    private readonly ColorRect _separator, _footerLine;
    private OrderRow[] _active = [];
    protected readonly Panel Frame;
    internal bool Visible => Frame.Visible;
    protected bool IsEditor => _back != null;

    protected SortPage(Control menu, string name, Action<Button, Action> bind, Action close, Action? back = null)
    {
        _bind = bind;
        Frame = new Panel { Name = name, Visible = false };
        menu.AddChild(Frame);
        Frame.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        Frame.OffsetLeft = -8 - Width;
        Frame.OffsetRight = -8;
        Frame.OffsetBottom = -384;
        Frame.AddThemeStyleboxOverride("panel", SortButtonStyle.Style("18283afc", "deb666", 2, 15));
        menu.Resized += FitToScreen;
        _reorder = new RowReorder(Frame);
        if (back != null)
        {
            _back = AddButton(Frame, "Back", 9, 11, 40, 40, back);
            _back.Draw += () =>
            {
                _back.DrawLine(new(11, 20), new(29, 20), SortGlyphs.Gold, 2, true);
                _back.DrawPolyline([new(19, 12), new(11, 20), new(19, 28)], SortGlyphs.Gold, 2, true);
            };
        }
        int start = back == null ? 18 : 53;
        _title = Caption(Frame, "Title", start, 10, Width - start - 79, 43);
        _title.AddThemeColorOverride("font_color", SortGlyphs.Gold);
        Frame.Draw += DrawHeader;
        _close = AddButton(Frame, "Close", Width - 55, 11, 40, 40, close);
        _close.Draw += () => SortGlyphs.Cross(_close);
        _separator = Divider();
        _footerLine = Divider();
    }

    private ColorRect Divider()
    {
        var line = new ColorRect { Color = new("456074"), Size = new(Inner, 1), MouseFilter = Control.MouseFilterEnum.Ignore };
        Frame.AddChild(line);
        return line;
    }

    protected void SetTitle(string text, KeywordText keywords)
    {
        _close.AccessibilityName = ModText.Current.Close;
        if (_back != null) _back.AccessibilityName = keywords.Back;
        SortButtonStyle.SetCaption(_title, text, 25);
        Frame.QueueRedraw();
    }

    private void DrawHeader()
    {
        var text = _title.GetThemeFont("font").GetStringSize(_title.Text, fontSize: _title.GetThemeFontSize("font_size"));
        var end = new Vector2(Frame.Size.X - 65, 32);
        Frame.DrawLine(new(_title.Position.X + text.X + 12, 32), end, new("73684e"), 1);
        SortGlyphs.Diamond(Frame, end, SortGlyphs.Gold, 4);
        var tip = Frame.Size - new Vector2(SortControl.RuleWidth / 2f, 1);
        Frame.DrawPolyline([tip + new Vector2(-8, 0), tip + new Vector2(0, 8), tip + new Vector2(8, 0)],
            new("deb666"), 2, true);
        Frame.DrawColoredPolygon([tip + new Vector2(-7, -2), tip + new Vector2(0, 6), tip + new Vector2(7, -2)],
            new("18283a"));
    }

    private void FitToScreen()
    {
        float room = Frame.GetParent<Control>().Size.Y + Frame.OffsetBottom - 10;
        Frame.Scale = Vector2.One * Math.Clamp(room / Frame.Size.Y, 0.1f, 1);
    }

    protected OrderRow AddItem(string id, int height, Action<int> move, Action? add, Action? remove)
    {
        var body = new Panel { Name = id, Size = new(Inner, height), Visible = false };
        Frame.AddChild(body);
        body.AddThemeStyleboxOverride("panel", remove == null
            ? SortButtonStyle.Style("273e50", "647f8f", 1)
            : SortButtonStyle.Style("1b5050", "4f948e", 1));
        int lineHeight = IsEditor ? 46 : 50;
        OrderRow? row = null;
        var handle = AddButton(body, "Handle", 2, 2, 38, lineHeight - 4, () => _reorder.Pick(row!));
        handle.Draw += () => SortGlyphs.Grip(handle);
        var number = Caption(body, "Number", 40, 0, 23, lineHeight, true);
        number.AddThemeColorOverride("font_color", SortGlyphs.Gold);
        Button? plus = null, cross = null;
        if (add != null)
        {
            plus = AddButton(Frame, "Add" + id, 18, 0, IsEditor ? (Inner - 6) / 2 : Inner, IsEditor ? 40 : 46, add);
            plus.Alignment = HorizontalAlignment.Left;
            SortButtonStyle.Apply(plus, IsEditor ? 40 : 98, 6, quiet: true);
            plus.Draw += () => SortGlyphs.Plus(plus);
        }
        if (remove != null)
        {
            cross = AddButton(body, "Remove", Inner - 46, 2, 44, lineHeight - 4, remove);
            cross.Draw += () =>
            {
                SortGlyphs.Cross(cross);
                cross.DrawLine(new(0, 10), new(0, cross.Size.Y - 10), new("527879"));
            };
        }
        row = new OrderRow(body, number, handle, plus, cross, move);
        _items.Add(row);
        _reorder.Attach(row);
        return row;
    }

    protected void Layout(OrderRow[] active, Button footer)
    {
        _reorder.SetRows(active);
        _focus.Clear();
        _focus.Add(_back == null ? [_close] : [_back, _close]);
        int y = 61;
        for (int i = 0; i < active.Length; i++)
        {
            var row = active[i];
            row.Body.Position = new(18, y);
            row.Body.Show();
            SortButtonStyle.SetCaption(row.Number, (i + 1).ToString(), 20);
            if (row.Remove != null) row.Remove.Disabled = active.Length == 1;
            _focus.Add(new[] { row.Handle, row.Action, row.Remove }.OfType<Button>().Where(b => !b.Disabled).ToArray());
            y += (int)row.Body.Size.Y + 6;
        }

        // Move focus before hiding an add/remove button, or the game will focus the hand.
        if (Frame.IsVisibleInTree())
        {
            var focus = Frame.GetViewport().GuiGetFocusOwner();
            var added = active.FirstOrDefault(row => row.Add != null && row.Add == focus);
            int removed = Array.FindIndex(_active, row => row.Remove != null && row.Remove == focus && !active.Contains(row));
            if (added != null) added.Handle.GrabFocus();
            else if (removed >= 0) active[Math.Min(removed, active.Length - 1)].Handle.GrabFocus();
        }
        _active = active;
        foreach (var row in _items)
        {
            row.Body.Visible = active.Contains(row);
            if (row.Add != null) row.Add.Visible = !row.Body.Visible;
        }
        var available = _items.Select(r => r.Add).OfType<Button>().Where(b => b.Visible).ToArray();
        _separator.Visible = available.Length > 0;
        if (_separator.Visible)
        {
            _separator.Position = new(18, y + 5);
            y += 13;
            int columns = IsEditor ? 2 : 1;
            for (int i = 0; i < available.Length; i += columns)
            {
                var line = available[i..Math.Min(available.Length, i + columns)];
                for (int col = 0; col < line.Length; col++) line[col].Position = new(18 + col * ((Inner + 6) / 2), y);
                _focus.Add(line);
                y += (int)line[0].Size.Y + 2;
            }
        }
        _footerLine.Visible = !IsEditor;
        _footerLine.Position = new(18, y + 4);
        footer.Position = new(18, y + 11);
        _focus.Add([footer]);
        Frame.OffsetTop = Frame.OffsetBottom - footer.Position.Y - footer.Size.Y - 16;
        Frame.PivotOffset = Frame.Size;
        FitToScreen();
    }

    internal void Hide() => Frame.Hide();
    internal bool CancelMove() => _reorder.Cancel();
    internal bool StepRow(Button current, int delta) => _reorder.Step(current, delta);

    internal void MoveFocus(Button current, int dx, int dy)
    {
        int row = _focus.FindIndex(buttons => buttons.Contains(current));
        if (row < 0) return;
        int column = Array.IndexOf(_focus[row], current);
        var target = _focus[(row + dy + _focus.Count) % _focus.Count];
        column = (Math.Min(column, target.Length - 1) + dx + target.Length) % target.Length;
        target[column].GrabFocus();
    }

    protected Button AddButton(Control parent, string name, int x, int y, int width, int height, Action action)
    {
        var button = new Button { Name = name, Position = new(x, y), Size = new(width, height), ClipText = true };
        parent.AddChild(button);
        SortButtonStyle.Apply(button, quiet: true);
        Bind(button, action);
        return button;
    }

    protected void Bind(Button button, Action action) =>
        _bind(button, () =>
        {
            if (!_reorder.ChooseDestination(button)) action();
        });

    protected static Label Caption(Control parent, string name, int x, int y, int width, int height, bool center = false)
    {
        var label = new Label
        {
            Name = name,
            Position = new(x, y),
            Size = new(width, height),
            ClipText = true,
            HorizontalAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        parent.AddChild(label);
        return label;
    }
}
