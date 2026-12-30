using Godot;

namespace HandSort;

// Each row keeps its own controls when it moves. Their focus, captions and direction follow it.
internal sealed class OrderRow(Panel body, Label number, Button handle, Button? add, Button? remove, Action<int> move)
{
    internal Panel Body { get; } = body;
    internal StyleBox Normal { get; } = body.GetThemeStylebox("panel");
    internal Label Number { get; } = number;
    internal Button Handle { get; } = handle;
    internal Button? Add { get; } = add;
    internal Button? Remove { get; } = remove;
    internal Button? Action { get; set; }
    internal Action<int> Move { get; } = move;

    internal void SetName(KeywordText text, string name, int fontSize)
    {
        Handle.AccessibilityName = $"{text.Move} {name}";
        if (Remove != null) Remove.AccessibilityName = $"{text.Remove} {name}";
        if (Add == null) return;
        Add.AccessibilityName = $"{text.Add} {name}";
        SortButtonStyle.SetCaption(Add, name, fontSize);
    }
}

// The two pages use the same pick-and-place, keyboard and pointer behavior.
internal sealed class RowReorder
{
    private const float DragThreshold = 4;
    private readonly StyleBoxFlat _marked = SortButtonStyle.Style("215a58", "ffdb87");
    private readonly ColorRect _line = new()
    {
        Color = SortGlyphs.Gold,
        Visible = false,
        ZIndex = 2,
        MouseFilter = Control.MouseFilterEnum.Ignore
    };
    private readonly Control _frame;
    private IReadOnlyList<OrderRow> _rows = [];
    private OrderRow? _picked, _pointer;
    private float _startY, _originY;

    internal RowReorder(Control frame)
    {
        _frame = frame;
        _frame.AddChild(_line);
        _frame.VisibilityChanged += () => Cancel();
        _frame.Resized += () => Cancel();
    }

    internal void SetRows(IReadOnlyList<OrderRow> rows)
    {
        Cancel();
        _rows = rows;
    }

    internal void Attach(OrderRow row)
    {
        row.Handle.MouseDefaultCursorShape = Control.CursorShape.Drag;
        row.Handle.GuiInput += input => Pointer(row, row.Handle, input);
        row.Body.GuiInput += input => Pointer(row, row.Body, input);
    }

    internal bool Cancel()
    {
        bool pending = _pointer != null || _picked != null;
        if (_pointer != null)
        {
            _pointer.Body.Position = new(_pointer.Body.Position.X, _originY);
            _pointer = null;
        }
        Unmark();
        _line.Hide();
        return pending;
    }

    private void Unmark()
    {
        if (_picked == null) return;
        _picked.Body.AddThemeStyleboxOverride("panel", _picked.Normal);
        _picked.Body.ZIndex = 0;
        _picked = null;
    }

    internal void Pick(OrderRow row)
    {
        if (_rows.Count <= 1) return;
        _picked = row;
        row.Body.AddThemeStyleboxOverride("panel", _marked);
        row.Body.ZIndex = 1;
    }

    internal bool ChooseDestination(Button button)
    {
        if (_picked == null) return false;
        var source = _picked;
        int index = IndexOf(button.GetParent());
        Cancel();
        if (index < 0) return false;
        Move(source, index);
        return true;
    }

    internal bool Step(Button button, int delta)
    {
        if (_picked != null && _picked.Handle != button) return false;
        int index = IndexOf(button.GetParent());
        if (index < 0 || _rows[index].Handle != button) return false;
        if (index + delta < 0 || index + delta >= _rows.Count) return false;
        Move(_rows[index], index + delta);
        return true;
    }

    private int IndexOf(Node body)
    {
        for (int i = 0; i < _rows.Count; i++)
            if (_rows[i].Body == body) return i;
        return -1;
    }

    private void Move(OrderRow source, int index)
    {
        if (_rows[index] != source) source.Move(index);
        if (source.Handle.IsVisibleInTree()) source.Handle.GrabFocus();
    }

    // Godot delivers motion and release to the control pressed initially, even beyond its bounds.
    // Work in the frame's coordinates so a scaled menu and a moving source use the same units.
    private void Pointer(OrderRow row, Control surface, InputEvent input)
    {
        if (input is not InputEventMouse mouse || _rows.Count <= 1) return;
        var point = mouse.Position + row.Body.Position;
        if (surface == row.Handle) point += surface.Position;
        if (mouse is InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
        {
            surface.AcceptEvent();
            if (click.Pressed)
            {
                if (_pointer != null) Cancel();
                _pointer = row;
                _originY = row.Body.Position.Y;
                _startY = point.Y;
            }
            else if (row == _pointer)
            {
                bool inside = new Rect2(Vector2.Zero, surface.Size).HasPoint(mouse.Position);
                Release(row, point, inside && (surface == row.Handle || _picked != null));
            }
        }
        else if (mouse is InputEventMouseMotion && row == _pointer)
        {
            if (!mouse.ButtonMask.HasFlag(MouseButtonMask.Left)) Cancel();
            else Drag(row, point.Y - _startY);
        }
    }

    private void Release(OrderRow row, Vector2 point, bool click)
    {
        // On a fast drop the release can be the first event past the drag threshold.
        float delta = point.Y - _startY;
        if (_line.Visible || Math.Abs(delta) >= DragThreshold)
        {
            int target = Destination(row, delta);
            Cancel();
            if (point.X >= -10 && point.X <= _frame.Size.X + 10) Move(row, target);
        }
        else
        {
            _pointer = null;
            if (click) row.Handle.EmitSignal(BaseButton.SignalName.Pressed);
        }
    }

    private void Drag(OrderRow row, float delta)
    {
        if (!_line.Visible)
        {
            if (Math.Abs(delta) < DragThreshold) return;
            Unmark();
            Pick(row);
        }
        int index = Destination(row, delta);
        var targetRow = _rows[index].Body;
        float top = _rows[0] == row ? _originY : _rows[0].Body.Position.Y;
        float end = (_rows[^1] == row ? _originY : _rows[^1].Body.Position.Y) + _rows[^1].Body.Size.Y;
        row.Body.Position = new(row.Body.Position.X, Math.Clamp(_originY + delta, top, end - row.Body.Size.Y));
        _line.Position = new(row.Body.Position.X, targetRow == row.Body ? _originY - 4 :
            targetRow.Position.Y + (delta > 0 ? targetRow.Size.Y + 2 : -4));
        _line.Size = new(row.Body.Size.X, 2);
        _line.Show();
    }

    private int Destination(OrderRow source, float delta)
    {
        int start = IndexOf(source.Body), target = start;
        float center = _originY + source.Handle.GetRect().GetCenter().Y + delta;
        int direction = Math.Sign(delta);
        if (direction == 0) return start;
        for (int i = start + direction; i >= 0 && i < _rows.Count; i += direction)
        {
            // The Keywords summary makes the row taller, but the grip stays at the top.
            var row = _rows[i];
            float inset = row.Handle.Size.Y * 0.35f;
            float threshold = row.Body.Position.Y + (direction > 0 ? inset : row.Body.Size.Y - inset);
            if ((center - threshold) * direction < 0) break;
            target = i;
        }
        return target;
    }
}
