using Godot;
using HandSort;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

internal sealed class ControlChecks : IDisposable
{
    // Exercise Godot's actual event dispatch without starting a combat.
    private sealed partial class TestUi : NCombatUi
    {
        public override void _Ready() { }
        public override void _ExitTree() { }
        public override void _Input(InputEvent e) { }
    }

    private sealed partial class TestHolder : NHandCardHolder
    {
        public override void _Ready() { }
        public override void _ExitTree() { }
    }

    private readonly SubViewport _viewport = new() { Size = new(1920, 1080) };
    private readonly TestUi _ui = new();
    private readonly NPlayerHand _hand = new();
    private readonly Control _holders = new() { FocusMode = Control.FocusModeEnum.All };
    private readonly TestHolder _card = new()
    {
        FocusMode = Control.FocusModeEnum.All,
        FocusNeighborBottom = ".",
        Position = new(900, 800),
        Size = new(200, 250)
    };
    private readonly List<SortPreferences> _requests = [];
    private readonly SortControl _control;
    private readonly Button _toggle, _rule;
    private readonly Rect2 _sortRect, _ruleRect;
    private readonly Control _menu, _picker;
    private readonly Label _extra;
    private SortPreferences _current;
    private bool _safe = true;
    private int _plays;

    private ControlChecks()
    {
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_viewport);
        _ui.Size = _viewport.Size;
        _viewport.AddChild(_ui);
        _card.GuiInput += input => { if (input is InputEventMouseButton { Pressed: true }) _plays++; };
        _ui.AddChild(_holders);
        _holders.AddChild(_card);
        typeof(NCombatUi).GetProperty(nameof(NCombatUi.Hand))!.SetValue(_ui, _hand);
        typeof(NPlayerHand).GetProperty(nameof(NPlayerHand.CardHolderContainer))!.SetValue(_hand, _holders);

        _control = new SortControl(_ui, Apply, () => _safe);
        _control.Update(_current);
        Check(_ui.HasNode("HandSort"), "missing combat control");
        _toggle = _ui.GetNode<Button>("HandSort/Toggle");
        _rule = _ui.GetNode<Button>("HandSort/Rule");
        _sortRect = _toggle.GetGlobalRect();
        _ruleRect = _rule.GetGlobalRect();
        _menu = _ui.GetNode<Control>("HandSort/Menu");
        _picker = _menu.GetNode<Control>("Picker");
        _extra = _rule.GetNode<Label>("Extra");
    }

    internal static void Run()
    {
        using var checks = new ControlChecks();
        checks.CheckToolbar();
        checks.CheckRuleSelection();
        checks.CheckDragging();
        checks.CheckGuardToggle();
        checks.CheckKeywordEditor();
        checks.CheckFocusRecovery();
        checks.CheckLockDuringInput();
        checks.CheckTeardown();
    }

    private void Apply(SortPreferences next)
    {
        _requests.Add(next);
        _current = next;
        _control.Update(next);
    }

    private void CheckToolbar()
    {
        Check(_toggle.ToggleMode && !_toggle.ButtonPressed && _toggle.Text == "Sort off" && _rule.Text.Contains("Type") &&
            _toggle.TooltipText.Length == 0 && _rule.TooltipText.Length == 0, "toolbar adds a hover explanation");
        Check(!_sortRect.Intersects(_ruleRect) && _sortRect.Position.X > 1720 &&
            _ruleRect.End.X <= 1920 && _ruleRect.End.Y < 780, "toolbar overlaps a focused tenth card or the exhaust pile");
        Click(_sortRect.GetCenter());
        Check(_requests.SequenceEqual([new SortPreferences(true, SortRule.Type)]), "mouse toggle fired the wrong action");
        Check(_toggle.ButtonPressed && _toggle.Text == "Sort on" && _toggle.GetGlobalRect() == _sortRect,
            "active button state or position");

        var unrelated = new Button { FocusNeighborBottom = "." };
        _holders.AddChild(unrelated);
        unrelated.GrabFocus();
        Press("ui_down");
        Check(unrelated.HasFocus(), "stole Down from an unrelated button in the hand");
        unrelated.Free();

        FromHand();
        var type = ButtonAt("Type/Handle");
        Check(type.HasFocus() && _picker.GetNode<Label>("Title").Text == "Sort by" &&
            ButtonAt("Type/Remove").Disabled && !_extra.Visible && ButtonAt("AddEnergy").Visible &&
            ButtonAt("AddKeywords").Visible && ButtonAt("AddRarity").Visible && !ButtonAt("AddType").Visible,
            "expected a permanent first row with exactly three unused sort keys");
        Check(!Press("controller_d_pad_down"), "blocked raw controller input before mapping");
        Check(Press("mega_select_card_1"), "leaked a hand shortcut");
        Check(Press("ui_cancel") && _rule.HasFocus() && _requests.Count == 1,
            "cancel leaked, changed rule or lost focus");
        Press("ui_left");
        Press("ui_select");
        Check(!_toggle.ButtonPressed && !_current.Enabled && _toggle.Text == "Sort off", "controller left sorting on");
        Press("ui_up");
        Check(_card.HasFocus(), "couldn't return to the hand");

        Click(_ruleRect.GetCenter());
        Click(_ruleRect.GetCenter());
        Check(!_menu.Visible && _rule.HasFocus() && _requests.Count == 2, "selector did not dismiss the menu");
    }

    private void CheckRuleSelection()
    {
        _requests.Clear();
        var type = ButtonAt("Type/Handle");
        var energy = ButtonAt("Energy/Handle");
        FromHand();
        Press("ui_down");
        Check(ButtonAt("AddKeywords").HasFocus(), "cannot reach unused keys with the controller");
        Press("ui_down");
        Press("ui_select");
        Check(energy.HasFocus() && !_current.Enabled && _menu.Visible && _requests.Count == 1 &&
            _current.Rules.SequenceEqual([SortRule.Type, SortRule.Energy]) && !ButtonAt("AddEnergy").Visible &&
            _extra.Visible && _extra.Text == "+1" && _rule.Text == "Type" && _rule.GetGlobalRect() == _ruleRect,
            "adding Energy while off changed the primary rule, focus or button geometry");
        var primary = RowColor(type);
        var secondary = RowColor(energy);
        Check(primary != secondary, "the primary sort rule has no accent");
        Press("ui_right");
        Press("ui_select");
        Check(_current.IsDescending(SortRule.Energy) && !_current.IsDescending(SortRule.Type),
            "changing Energy direction affected Type");
        Press("ui_left");
        Press("ui_select");
        Press("ui_up");
        Check(type.HasFocus() && _current.Rules[0] == SortRule.Type, "controller moved a row before confirmation");
        Press("ui_select");
        Check(energy.HasFocus() && _current.Rules[0] == SortRule.Energy && _rule.Text == "Energy" &&
            _rule.AccessibilityName.Contains("Descending") && _rule.AccessibilityName.Contains("Card type"),
            "controller could not move the second row and its direction to the top");
        Check(RowColor(energy) == primary && RowColor(type) == secondary, "primary accent did not follow the move");
        Check(KeyPress(Key.Down) && _current.Rules[0] == SortRule.Type && energy.HasFocus(),
            "keyboard Down did not move the handle or leaked into navigation");
        Check(KeyPress(Key.Up) && _current.Rules[0] == SortRule.Energy && energy.HasFocus(),
            "keyboard Up did not move the handle or leaked into navigation");
        Hit("Energy/Handle");
        Hit("Type/Direction");
        Check(_current.Rules[0] == SortRule.Type && !_current.IsDescending(SortRule.Type),
            "clicking a destination row unexpectedly flipped it");
        Hit("Energy/Handle");
        Check(RowColor(energy) != secondary, "a selected row looks unchanged");
        Check(Press("ui_cancel") && _menu.Visible && _current.Rules[0] == SortRule.Type, "cancel closed a marked row");
        Check(RowColor(energy) == secondary, "cancel left a highlight on Energy");
        foreach (bool enabled in new[] { true, false })
        {
            var expected = _current.Flip(SortRule.Energy) with { Enabled = enabled };
            Hit("Type/Handle");
            Click(_sortRect.GetCenter());
            Hit("Energy/Direction");
            Check(_current == expected, "the previous move captured the next click after toggling Sort");
        }
        Hit("Type/Handle");
        KeyPress(Key.Down);
        Check(_current.Rules[1] == SortRule.Type && type.HasFocus(), "keyboard Down ignored a marked handle");
        KeyPress(Key.Up);
        Check(_current.Rules[0] == SortRule.Type, "keyboard Up did not return the marked row");
    }

    private static Color RowColor(Button handle) => handle.GetParent<Panel>().GetThemeStylebox("panel") switch
    {
        StyleBoxFlat flat => flat.BgColor,
        StyleBoxTexture textured => textured.ModulateColor,
        _ => throw new InvalidOperationException("Missing row background.")
    };

    private void CheckDragging()
    {
        var type = ButtonAt("Type/Handle");
        var energy = ButtonAt("Energy/Handle");
        Hit("AddKeywords");
        Hit("AddRarity");
        Check(_extra.Text == "+3" && !ButtonAt("AddKeywords").Visible && !ButtonAt("AddRarity").Visible,
            "all keys should be active exactly once");
        var keywords = ButtonAt("Keywords/Handle");
        Drag(keywords, type.GetGlobalRect().GetCenter());
        Check(_current.Rules.SequenceEqual([SortRule.Keywords, SortRule.Type, SortRule.Energy, SortRule.Rarity]) &&
            _rule.Text == "Keywords" && !_picker.HasNode("Keywords/Direction") &&
            _picker.GetNode<Label>("Type/Number").Text == "2", "dragging a tall row up lost the order");
        Drag(type, keywords.GetGlobalRect().GetCenter());
        Check(_current.Rules[0] == SortRule.Type, "could not drag Type above Keywords");
        Drag(type, keywords.GetGlobalRect().GetCenter());
        Check(_current.Rules[0] == SortRule.Keywords && _current.Rules[1] == SortRule.Type,
            "dropping on the Keywords handle did not move Type below its summary");
        Drag(type, ButtonAt("Rarity/Handle").GetGlobalRect().GetCenter());
        Check(_current.Rules[^1] == SortRule.Type, "mouse could not drag down past two rows");
        Drag(type, energy.GetGlobalRect().GetCenter(), motion: false);
        Check(_current.Rules[1] == SortRule.Type, "quick drop missed its target between motion events");
        Hit("Type/Handle");
        Click(_picker.GetNode<Label>("Rarity/Title").GetGlobalRect().GetCenter());
        Check(_current.Rules[^1] == SortRule.Type, "destination label did not accept a marked row");
        int before = _requests.Count;
        Drag(type, keywords.GetGlobalRect().GetCenter(), cancel: true);
        Drag(type, keywords.GetGlobalRect().GetCenter() - new Vector2(500, 0));
        Check(_requests.Count == before && _menu.Visible, "escape or an outside drop committed a drag");
        var previousOrder = _current;
        Drag(type, keywords.GetGlobalRect().GetCenter(), beforeRelease: () => _safe = false);
        Check(_requests.Count == before && _current == previousOrder && !_menu.Visible && _toggle.Disabled,
            "a drag changed a rule as the hand locked");
        SetSafe(true);
        Click(_ruleRect.GetCenter());
        Check(type.GetGlobalRect().Position.Y > keywords.GetGlobalRect().Position.Y,
            "reopening after a cancelled drop left a displaced row");
        Hit("Energy/Remove");
        Hit("AddEnergy");
        Check(_current.Rules[^1] == SortRule.Energy && _current.IsDescending(SortRule.Energy),
            "re-adding a key lost its direction or duplicated it");
    }

    private void CheckGuardToggle()
    {
        var block = _picker.GetNode<CheckBox>("BlockWhileSorting");
        Check(!block.ButtonPressed && block.Text == "Block play while sorting", "guard checkbox default");
        block.GrabFocus();
        var beforeBlock = _current;
        Press("ui_select");
        Check(block.ButtonPressed && _current == (beforeBlock with { BlockWhileSorting = true }),
            "controller changed sort rules while toggling the guard");
        Hit("BlockWhileSorting");
        Check(!block.ButtonPressed && _current == beforeBlock, "mouse could not clear the guard");
    }

    private void CheckKeywordEditor()
    {
        Hit("Keywords/Edit");
        var panel = _menu.GetNode<Control>("KeywordOrder");
        Button GroupButton(string name) => panel.GetNode<Button>(name);
        var otherHandle = GroupButton("Other/Handle");
        Check(panel.IsVisibleInTree() && !_picker.Visible && !panel.HasNode("Other/Remove") &&
            !panel.HasNode("AddOther") && panel.GetNode<Label>("Title").Text == "Keyword order" &&
            otherHandle.HasFocus(), "incorrect keyword editor or removable Other");
        Check(_ui.GetNode("HandSort").FindChildren("*", "Control", owned: false).OfType<Control>()
            .All(c => string.IsNullOrEmpty(c.TooltipText)), "Hand Sort added a hover explanation");
        Check(Press("mega_select_card_1"), "keyword panel leaked a hand shortcut");
        Check(KeyPress(Key.Down) && _current.Groups[1] == KeywordGroup.Other && otherHandle.HasFocus(),
            "keyboard Down did not move the keyword");
        Check(KeyPress(Key.Up) && _current.Groups[0] == KeywordGroup.Other && otherHandle.HasFocus(),
            "keyboard Up did not restore the keyword");
        foreach (var name in new[] { "Ethereal", "Innate", "Retain", "Sly", "Exhaust", "Eternal" })
        {
            var add = GroupButton($"Add{name}");
            Check(add.IsVisibleInTree(), $"{name} was unavailable in the initial keyword editor");
            Click(add.GetGlobalRect().GetCenter());
        }
        _ui.Size = new(1920, 840);
        Check(panel.GetGlobalRect().Position.Y >= 0 &&
            panel.GetGlobalRect().End.Y < _toggle.GetGlobalRect().Position.Y, "keyword editor extends off the screen");
        Drag(otherHandle, GroupButton("Ethereal/Handle").GetGlobalRect().GetCenter());
        Check(_current.Groups[0] == KeywordGroup.Other && otherHandle.HasFocus(), "scaled editor drag lost Other");
        _ui.Size = _viewport.Size;
        Click(GroupButton("Retain/Remove").GetGlobalRect().GetCenter());
        Check(!_current.Groups.Contains(KeywordGroup.Retain) && GroupButton("AddRetain").Visible,
            "removing a keyword failed");
        Click(GroupButton("AddRetain").GetGlobalRect().GetCenter());
        Check(_current.Groups[0] == KeywordGroup.Retain && _current.Groups[1] == KeywordGroup.Other && !_current.Enabled,
            "new keywords should go before Other and keep the global state");
        Press("ui_select");
        Press("ui_down");
        Press("ui_select");
        Check(_current.Groups[0] == KeywordGroup.Other && _current.Groups[1] == KeywordGroup.Retain,
            "keyword handle and controller destination");
        Check(Press("ui_cancel") && ButtonAt("Keywords/Edit").HasFocus() && _picker.IsVisibleInTree(),
            "keyword cancel did not return to the pencil");
        var summary = _picker.GetNode<Label>("Keywords/Edit/Summary");
        Check(ButtonAt("Keywords/Edit").GetGlobalRect().Encloses(summary.GetGlobalRect()),
            "the pencil focus border crosses the keyword summary");
        Check(summary.Text.StartsWith("Others") &&
            ButtonAt("Keywords/Edit").AccessibilityName.Contains("Eternal"), "lost compact or full group order");
        Hit("Keywords/Edit");
        Click(GroupButton("Done").GetGlobalRect().GetCenter());
        Check(ButtonAt("Keywords/Edit").HasFocus() && _picker.IsVisibleInTree(), "Done lost focus");
        Hit("Keywords/Edit");
        Click(GroupButton("Close").GetGlobalRect().GetCenter());
        Check(!_menu.Visible && _rule.HasFocus(), "editor close button");
        Click(_ruleRect.GetCenter());
        Hit("Keywords/Edit");
        _requests.Clear();
        Click(_card.GetGlobalRect().GetCenter());
        Check(!_menu.Visible && _plays == 0 && _requests.Count == 0, "panel dismissal played a card");
    }

    private void CheckFocusRecovery()
    {
        void LockMenu()
        {
            FromHand();
            SetSafe(false);
            Check(!_menu.Visible && _toggle.Disabled, "queued play left menu active");
        }

        LockMenu();
        SetSafe(true);
        Check(_card.HasFocus(), "queued play lost controller focus");
        FromHand();
        Hit("Keywords/Edit");
        var panel = _menu.GetNode<Control>("KeywordOrder");
        SetSafe(false);
        Check(!panel.IsVisibleInTree() && !_menu.Visible, "unsafe keyword panel left open");
        SetSafe(true);
        Check(_card.HasFocus(), "closing a locked keyword panel lost hand focus");
        _current = new(false, SortRule.Energy);
        _control.Update(_current);
        LockMenu();
        var other = new Button();
        _ui.AddChild(other);
        other.GrabFocus();
        SetSafe(true);
        Check(other.HasFocus(), "unlock stole focus from another control");
        _card.GrabFocus();
        LockMenu();
        other.GrabFocus();
        other.ReleaseFocus();
        SetSafe(true);
        Check(_viewport.GuiGetFocusOwner() == null, "restored focus after another control took it");
        _card.GrabFocus();
        LockMenu();
        _card.Hide();
        SetSafe(true);
        Check(_holders.HasFocus(), "missing hand fallback after the focused card left");
        _card.Show();

        Click(_ruleRect.GetCenter());
        SetSafe(false);
        SetSafe(true);
        Check(_viewport.GuiGetFocusOwner() == null, "mouse-only interaction focused the hand");
    }

    private void CheckLockDuringInput()
    {
        _requests.Clear();
        Click(_ruleRect.GetCenter());
        Click(_sortRect.GetCenter());
        Check(_picker.IsVisibleInTree() && _requests.Count == 1 && _requests[0].Enabled &&
            ButtonAt("Energy/Handle").HasFocus(), "sort toggle closed the picker or stole focus");
        Press("ui_cancel");
        _requests.Clear();
        _current = new(false, SortRule.Energy);
        _control.Update(_current);
        Click(_ruleRect.GetCenter());
        Click(_card.GetGlobalRect().GetCenter());
        Check(!_menu.Visible && _plays == 0, "outside click reached the hand");

        Click(_ruleRect.GetCenter());
        _card.GrabFocus();
        Check(!_menu.Visible, "focus returned to gameplay with the menu open");
        Click(_ruleRect.GetCenter());
        Press("ui_up");
        _safe = false;
        Press("ui_select");
        Check(_requests.Count == 0, "unsafe rule change");
        _current = new(false, SortRule.Energy);
        _control.Update(_current);
        Check(_toggle.Disabled && _rule.Disabled && !_menu.Visible, "unsafe menu left open");
        Click(_sortRect.GetCenter());
        Check(_requests.Count == 0, "unsafe toggle");
        SetSafe(true);
        Check(!_rule.Disabled && !_toggle.Disabled, "still disabled after unlocking");
        // A play can lock the hand between a mouse press and release within the same frame.
        Click(_ruleRect.GetCenter());
        ClickWhileLocking(ButtonAt("Energy/Direction").GetGlobalRect().GetCenter());
        Check(_requests.Count == 0 && !_menu.Visible && _toggle.Disabled, "accepted a direction change during a lock");
        _safe = true;
        _viewport.GetTree().EmitSignal(SceneTree.SignalName.ProcessFrame);
        Click(_ruleRect.GetCenter());
        Check(_menu.Visible && ButtonAt("Energy/Direction").AccessibilityName.Contains("Ascending"),
            "lock left a rejected direction selected");
        Click(_ruleRect.GetCenter());
        ClickWhileLocking(_sortRect.GetCenter());
        Check(_requests.Count == 0 && _toggle.Disabled && !_toggle.ButtonPressed && _toggle.Text == "Sort off",
            "rejected release changed the toggle state");
        SetSafe(true);
    }

    private void CheckTeardown()
    {
        _requests.Clear();
        _toggle.GrabFocus();
        Press("ui_accept");
        Check(_requests.Count == 1 && _requests[^1].Enabled, "overlapping accept actions toggled twice");
        _control.Dispose();
        _toggle.EmitSignal(BaseButton.SignalName.Pressed);
        Check(_requests.Count == 1, "queued press reached a disposed control");
        Check(!_ui.HasNode("HandSort"), "retained UI after teardown");
        _card.GrabFocus();
        Press("ui_down");
        Check(_card.HasFocus(), "retained hand input handler after teardown");
        using var next = new SortControl(_ui, _requests.Add, () => _safe);
        next.Update(new(true, SortRule.Energy));
        Press("ui_down");
        Press("ui_select");
        Check(_requests.Count == 2 && !_requests[^1].Enabled, "second fight did not have exactly one control");
        _viewport.RemoveChild(_ui);
        _ui.Free();
    }

    private Button ButtonAt(string name) => _picker.GetNode<Button>(name);

    private void Hit(string name)
    {
        var target = ButtonAt(name);
        Check(target.IsVisibleInTree(), $"missing picker action {name}");
        Click(target.GetGlobalRect().GetCenter());
    }

    private void FromHand()
    {
        _card.GrabFocus();
        Press("ui_down");
        Check(_toggle.HasFocus(), "can't enter sort control from a hand card");
        Press("ui_right");
        Check(_rule.HasFocus(), "can't reach rule selector");
        Press("ui_select");
        Check(_menu.Visible, "couldn't open selector from the hand");
    }

    private void SetSafe(bool value)
    {
        _safe = value;
        _control.Update(_current);
    }

    private bool Press(string action)
    {
        _viewport.PushInput(new InputEventAction { Action = action, Pressed = true }, true);
        bool handled = _viewport.IsInputHandled();
        _viewport.PushInput(new InputEventAction { Action = action, Pressed = false }, true);
        return handled;
    }

    private bool KeyPress(Key key)
    {
        _viewport.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true }, true);
        bool handled = _viewport.IsInputHandled();
        _viewport.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false }, true);
        return handled;
    }

    private void Drag(Button handle, Vector2 target, bool cancel = false, bool motion = true, Action? beforeRelease = null)
    {
        var start = handle.GetGlobalRect().GetCenter();
        _viewport.PushInput(new InputEventMouseMotion { Position = start }, true);
        SendMouseButton(start, true);
        if (motion)
        {
            var delta = (target - start) / 5;
            for (int i = 1; i <= 5; i++)
                _viewport.PushInput(new InputEventMouseMotion
                { Position = start + i * delta, Relative = delta, ButtonMask = MouseButtonMask.Left }, true);
        }
        if (cancel) Press("ui_cancel");
        beforeRelease?.Invoke();
        SendMouseButton(target, false);
    }

    private void ClickWhileLocking(Vector2 point)
    {
        _viewport.PushInput(new InputEventMouseMotion { Position = point }, true);
        SendMouseButton(point, true);
        _safe = false;
        SendMouseButton(point, false);
    }

    private void Click(Vector2 point)
    {
        _viewport.PushInput(new InputEventMouseMotion { Position = point }, true);
        SendMouseButton(point, true);
        SendMouseButton(point, false);
    }

    private void SendMouseButton(Vector2 point, bool down) =>
        _viewport.PushInput(new InputEventMouseButton
        { Position = point, ButtonIndex = MouseButton.Left, Pressed = down }, true);

    public void Dispose()
    {
        _control.Dispose();
        _viewport.Free();
        _hand.Free();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"HandSort UI failed: {message}.");
    }
}
