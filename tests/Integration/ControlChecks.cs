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
        checks.CheckFocusFeedback();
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
        CheckFocus(_toggle, visible: false);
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
        Check(_picker.GetGlobalRect().End.X == _ruleRect.End.X, "the sort menu does not align with the toolbar");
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

    private static void CheckFocus(Button button, bool visible)
    {
        Check(button.HasFocus(), $"lost focus on {button.GetPath()}");
        Check((button.GetThemeStylebox("focus") is not StyleBoxEmpty) == visible,
            $"expected focus outline on {button.GetPath()} to be {(visible ? "visible" : "hidden")}");
    }

    private void CheckFocusFeedback()
    {
        _card.GrabFocus();
        KeyPress(Key.Tab);
        CheckFocus(_rule, visible: true);

        Click(_ruleRect.GetCenter());
        var handle = ButtonAt("Type/Handle");
        var direction = ButtonAt("Type/Direction");
        CheckFocus(handle, visible: false);
        Press("mega_select_card_1");
        CheckFocus(handle, visible: false);
        Press("ui_right");
        CheckFocus(direction, visible: true);
        _viewport.GetTree().EmitSignal(SceneTree.SignalName.ProcessFrame);
        CheckFocus(direction, visible: true);
        MoveMouse(new(500, 500));
        CheckFocus(direction, visible: false);
        Press("ui_left");
        CheckFocus(handle, visible: true);
        Hit("Type/Direction");
        CheckFocus(direction, visible: false);
        Hit("Type/Direction");
        CheckFocus(direction, visible: false);
        CheckTabOrder(_picker, "Type/Direction", "AddKeywords", "AddEnergy", "AddRarity", "BlockWhileSorting");
        Hit("Type/Handle");
        CheckFocus(handle, visible: false);
        KeyPress(Key.Escape);
        CheckFocus(_rule, visible: true);
        MoveMouse(new(600, 500));
        CheckFocus(_rule, visible: false);
    }

    private void CheckTabOrder(Control page, params string[] paths)
    {
        int before = _requests.Count;
        page.GetNode<Button>(paths[0]).GrabFocus();
        for (int i = 1; i < paths.Length; i++)
        {
            KeyPress(Key.Tab);
            CheckFocus(page.GetNode<Button>(paths[i]), visible: true);
        }
        for (int i = paths.Length - 2; i >= 0; i--)
        {
            KeyPress(Key.Tab, shift: true);
            CheckFocus(page.GetNode<Button>(paths[i]), visible: true);
        }
        Check(_requests.Count == before, "tabbing changed the sort settings");
    }

    private void CheckRuleSelection()
    {
        _requests.Clear();
        var type = ButtonAt("Type/Handle");
        var energy = ButtonAt("Energy/Handle");
        FromHand();
        var addEnergy = ButtonAt("AddEnergy");
        float titleX = addEnergy.GetGlobalRect().Position.X + addEnergy.GetThemeStylebox("normal").ContentMarginLeft;
        Press("ui_down");
        Check(ButtonAt("AddKeywords").HasFocus(), "cannot reach unused keys with the controller");
        Press("ui_down");
        Press("ui_select");
        Check(energy.HasFocus() && !_current.Enabled && _menu.Visible && _requests.Count == 1 &&
            _current.Rules.SequenceEqual([SortRule.Type, SortRule.Energy]) && !ButtonAt("AddEnergy").Visible &&
            _extra.Visible && _extra.Text == "+1" && _rule.Text == "Type" && _rule.GetGlobalRect() == _ruleRect,
            "adding Energy while off changed the primary rule, focus or button geometry");
        Check(_picker.GetNode<Label>("Energy/Title").GetGlobalRect().Position.X == titleX,
            "the Energy caption shifted sideways when added");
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
        CheckFocus(energy, visible: false);
        Check(Press("ui_cancel") && _menu.Visible && _current.Rules[0] == SortRule.Type, "cancel closed a marked row");
        CheckFocus(energy, visible: true);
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

    private static void CheckRowHighlights(params Button[] buttons)
    {
        foreach (var button in buttons)
            foreach (string state in new[] { "hover", "pressed", "focus" })
            {
                var box = (StyleBoxFlat)button.GetThemeStylebox(state);
                float width = button.Size.X + box.ExpandMarginLeft + box.ExpandMarginRight;
                int radius = box.CornerRadiusTopLeft;
                Check(box.ExpandMarginLeft < 0 && box.ExpandMarginRight < 0 &&
                    box.ExpandMarginTop < 0 && box.ExpandMarginBottom < 0 &&
                    radius == box.CornerRadiusTopRight && radius == box.CornerRadiusBottomLeft &&
                    radius == box.CornerRadiusBottomRight && radius > 0,
                    $"{button.GetPath()} needs an inset, rounded {state} highlight");
                Check(button.Name == "Handle" ? radius <= width / 4 : radius >= 10,
                    $"{button.GetPath()} has the wrong {state} shape for its width");
            }
    }

    private void CheckDragging()
    {
        var type = ButtonAt("Type/Handle");
        var energy = ButtonAt("Energy/Handle");
        Hit("AddKeywords");
        Hit("AddRarity");
        Check(_extra.Text == "+3" && !ButtonAt("AddKeywords").Visible && !ButtonAt("AddRarity").Visible,
            "all keys should be active exactly once");
        var keywords = ButtonAt("Keywords/Handle");
        CheckRowHighlights(type, ButtonAt("Type/Direction"), ButtonAt("Type/Remove"), keywords, ButtonAt("Keywords/Edit"));
        Drag(energy, energy.GetGlobalRect().GetCenter() - new Vector2(0, 22), beforeRelease: () =>
        {
            var row = energy.GetParent<Panel>();
            var line = _picker.GetChildren().OfType<ColorRect>().Single(c => c.Visible && c.Color == SortGlyphs.Gold);
            Check(line.ZIndex < row.ZIndex && line.GetGlobalRect().Position.X < row.GetGlobalRect().Position.X &&
                line.GetGlobalRect().End.X > row.GetGlobalRect().End.X,
                "the drop line must stay visible at both ends without crossing the dragged label");
        });
        Drag(keywords, type.GetGlobalRect().GetCenter(), grabFraction: 0.15f);
        Check(_current.Rules.SequenceEqual([SortRule.Keywords, SortRule.Type, SortRule.Energy, SortRule.Rarity]) &&
            _rule.Text == "Keywords" && !_picker.HasNode("Keywords/Direction") &&
            _picker.GetNode<Label>("Type/Number").Text == "2", "dragging from the top of the grip missed Type");
        Drag(type, _picker.GetNode<Control>("Keywords/Edit/Summary").GetGlobalRect().GetCenter());
        Check(_current.Rules[0] == SortRule.Type, "dropping on the preview did not move Type above Keywords");
        Drag(type, _picker.GetNode<Label>("Keywords/Edit/Title").GetGlobalRect().GetCenter());
        Check(_current.Rules[0] == SortRule.Keywords && _current.Rules[1] == SortRule.Type,
            "dropping on the title did not move Type below Keywords");
        Drag(keywords, type.GetGlobalRect().GetCenter(), motion: false, grabFraction: 0.85f);
        Check(_current.Rules[1] == SortRule.Keywords, "quick drop from the bottom of the grip missed Type");
        Drag(keywords, type.GetGlobalRect().GetCenter());
        Check(_current.Rules[0] == SortRule.Keywords, "the center of the Keywords grip did not respond");
        var preview = _picker.GetNode<Control>("Keywords/Edit/Summary").GetGlobalRect();
        Drag(type, new(preview.GetCenter().X, preview.End.Y - 3), motion: false);
        Check(_current.Rules[0] == SortRule.Type, "a quick drop near the bottom of the preview missed Keywords");
        var title = _picker.GetNode<Label>("Keywords/Edit/Title").GetGlobalRect();
        Drag(type, new(title.GetCenter().X, title.Position.Y + 3));
        Check(_current.Rules[0] == SortRule.Keywords, "a drop near the top of the title missed Keywords");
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
        CheckTabOrder(_picker, "Close", "Keywords/Handle", "Keywords/Edit", "Keywords/Remove",
            "Rarity/Handle", "Rarity/Direction", "Rarity/Remove", "Type/Handle", "Type/Direction", "Type/Remove",
            "Energy/Handle", "Energy/Direction", "Energy/Remove", "BlockWhileSorting");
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
        var done = GroupButton("Done");
        CheckFocus(otherHandle, visible: false);
        Check(done.Size == new Vector2(194, 44) && done.GetRect().GetCenter().X == panel.Size.X / 2,
            "Done should be one keyword column wide and centered");
        Check(panel.IsVisibleInTree() && !_picker.Visible && !panel.HasNode("Other/Remove") &&
            !panel.HasNode("AddOther") && panel.GetNode<Label>("Title").Text == "Keyword order" &&
            otherHandle.HasFocus(), "incorrect keyword editor or removable Other");
        Check(_ui.GetNode("HandSort").FindChildren("*", "Control", owned: false).OfType<Control>()
            .All(c => string.IsNullOrEmpty(c.TooltipText)), "Hand Sort added a hover explanation");
        Check(Press("mega_select_card_1"), "keyword panel leaked a hand shortcut");
        Check(KeyPress(Key.Down) && _current.Groups[1] == KeywordGroup.Other && otherHandle.HasFocus(),
            "keyboard Down did not move the keyword");
        CheckFocus(otherHandle, visible: true);
        CheckRowHighlights(otherHandle, GroupButton("Unplayable/Remove"));
        CheckTabOrder(panel, "Back", "Close", "Unplayable/Handle", "Unplayable/Remove", "Other/Handle",
            "AddEthereal", "AddInnate", "AddRetain", "AddSly", "AddExhaust", "AddEternal", "Done");
        otherHandle.GrabFocus();
        Check(KeyPress(Key.Up) && _current.Groups[0] == KeywordGroup.Other && otherHandle.HasFocus(),
            "keyboard Up did not restore the keyword");
        foreach (var name in new[] { "Ethereal", "Innate", "Retain", "Sly", "Exhaust", "Eternal" })
        {
            var add = GroupButton($"Add{name}");
            Check(add.IsVisibleInTree(), $"{name} was unavailable in the initial keyword editor");
            Click(add.GetGlobalRect().GetCenter());
        }
        _ui.Size = new(1920, 840);
        Check(panel.GetGlobalRect().End.X == _ruleRect.End.X, "the scaled keyword editor does not align with the toolbar");
        Check(Mathf.IsEqualApprox(done.GetGlobalRect().GetCenter().X, panel.GetGlobalRect().GetCenter().X),
            "Done shifted sideways with all keyword groups active");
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
        var summary = _picker.GetNode<RichTextLabel>("Keywords/Edit/Summary");
        Check(ButtonAt("Keywords/Edit").GetGlobalRect().Encloses(summary.GetGlobalRect()),
            "the pencil focus border crosses the keyword summary");
        var grip = ButtonAt("Keywords/Handle").GetGlobalRect();
        var ruleNumber = _picker.GetNode<Label>("Keywords/Number");
        var groupNumber = panel.GetNode<Label>("Other/Number");
        Check(ruleNumber.GetThemeFontSize("font_size") < groupNumber.GetThemeFontSize("font_size") &&
            ruleNumber.GetThemeColor("font_color").V < groupNumber.GetThemeColor("font_color").V,
            "sort rule numbers should be smaller and dimmer than keyword group numbers");
        var number = ruleNumber.GetGlobalRect();
        var preview = summary.GetGlobalRect();
        Check(grip.GetCenter().Y == _picker.GetNode<Panel>("Keywords").GetGlobalRect().GetCenter().Y &&
            grip.End.Y >= preview.End.Y && grip.End.X < preview.Position.X,
            "the Keywords grip must be centered beside both lines without covering the preview");
        Check(preview.Position.X >= number.Position.X && preview.Position.X <= number.GetCenter().X &&
            preview.Position.Y >= number.End.Y, "the keyword preview must start under the priority number");
        var caption = summary.GetParsedText();
        Check(caption.StartsWith("Others") && caption.EndsWith("+5") &&
            ButtonAt("Keywords/Edit").AccessibilityName.Contains("Eternal"), "lost compact or full group order");
        Click(new(preview.Position.X + 5, preview.GetCenter().Y));
        Check(panel.IsVisibleInTree(), "clicking the first word of the preview did not open the editor");
        Click(done.GetGlobalRect().GetCenter() - new Vector2(130, 0));
        Check(panel.IsVisibleInTree(), "the empty space beside Done still accepts clicks");
        Click(done.GetGlobalRect().GetCenter());
        Check(ButtonAt("Keywords/Edit").HasFocus() && _picker.IsVisibleInTree(), "Done lost focus");
        CheckFocus(ButtonAt("Keywords/Edit"), visible: false);
        Hit("Keywords/Edit");
        Check(Press("ui_up") && Press("ui_up") && done.HasFocus() && Press("ui_select") &&
            ButtonAt("Keywords/Edit").HasFocus(), "controller could not return through Done");
        CheckFocus(ButtonAt("Keywords/Edit"), visible: true);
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
        CheckFocus(_toggle, visible: true);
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

    private bool KeyPress(Key key, bool shift = false)
    {
        void Send(bool pressed) => _viewport.PushInput(new InputEventKey
        {
            Keycode = key,
            PhysicalKeycode = key,
            ShiftPressed = shift,
            Pressed = pressed
        }, true);

        Send(true);
        bool handled = _viewport.IsInputHandled();
        Send(false);
        return handled;
    }

    private void Drag(Button handle, Vector2 target, bool cancel = false, bool motion = true,
        Action? beforeRelease = null, float grabFraction = 0.5f)
    {
        var rect = handle.GetGlobalRect();
        var start = rect.Position + rect.Size * new Vector2(0.5f, grabFraction);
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

    private void MoveMouse(Vector2 point)
    {
        // Move outside the mod, where no Hand Sort button receives a GUI event.
        Input.ParseInputEvent(new InputEventMouseMotion
        {
            Position = point,
            GlobalPosition = point,
            Relative = point - _viewport.GetWindow().GetMousePosition()
        });
        Input.FlushBufferedEvents();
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
