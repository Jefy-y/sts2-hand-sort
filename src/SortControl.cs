using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HandSort;

internal sealed class SortControl : IDisposable
{
    private readonly NCombatUi _ui;
    private readonly Func<bool> _canInteract;
    private readonly LocManager? _locale = LocManager.Instance;
    private readonly Font _baseFont;
    private readonly Control _root = new()
    {
        Name = "HandSort",
        MouseFilter = Control.MouseFilterEnum.Ignore,
        AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
        LayoutDirection = Control.LayoutDirectionEnum.Ltr
    };
    private readonly Control _menu = new() { Name = "Menu", Visible = false };
    private readonly Button _toggle, _rule, _type, _energy;
    private Control? _handFocus, _returnFocus;
    private SortRule _selected;
    private bool _enabled, _resumeHand, _disposed;

    internal SortControl(NCombatUi ui, Action toggle, Action<SortRule> choose, Func<bool> canInteract)
    {
        _ui = ui;
        _canInteract = canInteract;
        var label = ui.EndTurnButton?.GetNodeOrNull<Label>("Visuals/Label");
        _baseFont = SortButtonStyle.BaseFont(label, _locale?.Language);
        ui.AddChild(_root);
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Above the exhaust pile, just outside the rightmost focused card of a ten-card hand.
        _toggle = ButtonAt(_root, "Toggle", -194, -372, 92, toggle, toggleMode: true);
        _rule = ButtonAt(_root, "Rule", -100, -372, 88, OpenMenu);
        _rule.Icon = _rule.GetThemeIcon("arrow", "OptionButton");
        _rule.IconAlignment = HorizontalAlignment.Right;
        _root.AddChild(_menu);
        _menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _menu.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true })
            {
                _menu.AcceptEvent();
                CloseMenu();
            }
        };
        _type = ButtonAt(_menu, "Type", -100, -472, 88, () => Choose(SortRule.Type));
        _energy = ButtonAt(_menu, "Energy", -100, -422, 88, () => Choose(SortRule.Energy));
        RefreshLanguage();
        _locale?.SubscribeToLocaleChange(RefreshLanguage);

        var viewport = _root.GetViewport();
        viewport.GuiFocusChanged += OnFocus;
        OnFocus(viewport.GuiGetFocusOwner());
        _root.GetTree().ProcessFrame += RefreshLock;
        _root.TreeExiting += Disconnect;

        void Choose(SortRule value)
        {
            CloseMenu();
            if (value != _selected) choose(value);
        }
    }

    internal void Update(bool enabled, SortRule rule)
    {
        _enabled = enabled;
        _selected = rule;
        _toggle.SetPressedNoSignal(enabled);
        RefreshStateText(ModText.For(_locale?.Language));
        RefreshLock();
    }

    private void RefreshLanguage()
    {
        string language = _locale?.Language ?? "eng";
        var text = ModText.For(language);
        _root.Theme = SortButtonStyle.ThemeFor(language, _baseFont);
        _rule.TooltipText = text.RuleTip;
        SortButtonStyle.SetCaption(_type, text.Type);
        SortButtonStyle.SetCaption(_energy, text.Energy);
        RefreshStateText(text);
    }

    private void RefreshStateText(ModText text)
    {
        SortButtonStyle.SetCaption(_toggle, _enabled ? text.SortOn : text.SortOff);
        _toggle.TooltipText = _enabled ? text.RestoreTip : text.SortTip;
        SortButtonStyle.SetCaption(_rule, _selected == SortRule.Type ? text.Type : text.Energy);
    }

    private void RefreshLock()
    {
        bool locked = !_canInteract();
        if (_toggle.Disabled == locked) return;
        var focus = _root.GetViewport().GuiGetFocusOwner();
        bool? directional = NGame.Instance?.InputManager?.ControllerManager?.IsUsingDirectionalNavigation;
        // Hiding the selector drops focus. Only resume if no other control took it during the lock.
        if (locked)
            _resumeHand = focus != null && _root.IsAncestorOf(focus) && (directional ?? (_returnFocus != null));
        _toggle.Disabled = _rule.Disabled = locked;
        _toggle.FocusMode = _rule.FocusMode = locked ? Control.FocusModeEnum.None : Control.FocusModeEnum.All;
        if (locked) _menu.Hide();
        else if (_resumeHand && focus == null && directional != false) ReturnToHand();
    }

    private void OpenMenu()
    {
        _menu.Show();
        (_selected == SortRule.Type ? _type : _energy).GrabFocus();
    }

    private void CloseMenu()
    {
        _menu.Hide();
        _rule.GrabFocus();
    }

    // The game rewrites card neighbors after every layout. Listen only to the focused holder.
    private void OnFocus(Control? focus)
    {
        if (focus != null && !_root.IsAncestorOf(focus))
        {
            _resumeHand = false;
            _returnFocus = null;
        }
        if (_menu.Visible && focus?.GetParent() != _menu) _menu.Hide();
        if (GodotObject.IsInstanceValid(_handFocus)) _handFocus!.GuiInput -= FromHand;
        var holders = _ui.Hand?.CardHolderContainer;
        _handFocus = focus == holders || (focus is NHandCardHolder && focus.GetParent() == holders) ? focus : null;
        if (_handFocus != null) _handFocus.GuiInput += FromHand;
    }

    private void FromHand(InputEvent e)
    {
        if (!e.IsActionPressed("ui_down") || !_canInteract()) return;
        _returnFocus = _handFocus;
        _handFocus!.AcceptEvent();
        _toggle.GrabFocus();
    }

    private void Navigate(Button button, InputEvent e, Action activate)
    {
        if (e is InputEventMouse || !e.IsPressed()) return;
        if (e.IsActionPressed("ui_select") || e.IsActionPressed("ui_accept"))
            activate();
        else if (_menu.Visible)
        {
            if (e.IsActionPressed("ui_cancel") || e is InputEventKey { Keycode: Key.Escape }) CloseMenu();
            else if (e.IsActionPressed("ui_up") || e.IsActionPressed("ui_down"))
                (button == _type ? _energy : _type).GrabFocus();
            // NInputManager converts raw controller and keyboard events to actions in unhandled input.
            else if (e is not InputEventAction action || Controller.AllControllerInputs.Contains(action.Action))
                return;
        }
        else if (e.IsActionPressed("ui_left") || e.IsActionPressed("ui_right"))
            (button == _toggle ? _rule : _toggle).GrabFocus();
        else if (e.IsActionPressed("ui_up") || e.IsActionPressed("ui_cancel"))
            ReturnToHand();
        else return;
        button.AcceptEvent();
    }

    private void ReturnToHand()
    {
        var target = _returnFocus;
        if (!CanFocus(target) || target!.GetParent() != _ui.Hand?.CardHolderContainer)
            target = _ui.Hand?.DefaultFocusedControl;
        if (CanFocus(target)) target!.GrabFocus();

        static bool CanFocus(Control? node) => GodotObject.IsInstanceValid(node) && node!.IsVisibleInTree() &&
            !node.IsQueuedForDeletion() && node.GetFocusModeWithOverride() != Control.FocusModeEnum.None;
    }

    private Button ButtonAt(Control parent, string name, int x, int y, int width, Action action, bool toggleMode = false)
    {
        var button = new Button { Name = name, ClipText = true, ToggleMode = toggleMode };
        parent.AddChild(button);
        button.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        button.OffsetLeft = x;
        button.OffsetRight = x + width;
        button.OffsetTop = y;
        button.OffsetBottom = y + 48;
        button.Pressed += Activate;
        button.GuiInput += e => Navigate(button, e, Activate);

        SortButtonStyle.Apply(button);
        return button;

        void Activate()
        {
            if (_disposed) return;
            RefreshLock();
            if (!_toggle.Disabled) action();
            // Godot flips a mouse toggle before delivering Pressed, even if the hand just locked.
            else if (button == _toggle) _toggle.SetPressedNoSignal(_enabled);
        }
    }

    private void Disconnect()
    {
        _disposed = true;
        _locale?.UnsubscribeToLocaleChange(RefreshLanguage);
        _root.GetTree().ProcessFrame -= RefreshLock;
        _root.GetViewport().GuiFocusChanged -= OnFocus;
        OnFocus(null);
        _returnFocus = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _ui.RemoveChild(_root);
        _root.QueueFree();
    }
}
