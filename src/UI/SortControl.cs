using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HandSort;

internal sealed class SortControl : IDisposable
{
    internal const int RuleWidth = 108;
    private const int ToggleWidth = 80;
    private readonly NCombatUi _ui;
    private readonly Action<SortPreferences> _apply;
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
    private readonly Button _toggle, _rule;
    private readonly Label _extra;
    private readonly SortPicker _picker;
    private KeywordPanel? _panel;
    private Control? _handFocus, _returnFocus;
    private SortPreferences _preferences;
    private bool _resumeHand, _disposed;

    internal bool EditingKeywords => _menu.Visible && _panel is { Visible: true };
    internal void RefreshGroups(HandView view) => _panel?.RefreshPreview(view);

    internal SortControl(NCombatUi ui, Action<SortPreferences> apply, Func<bool> canInteract)
    {
        _ui = ui;
        _apply = apply;
        _canInteract = canInteract;
        var label = ui.EndTurnButton?.GetNodeOrNull<Label>("Visuals/Label");
        _baseFont = SortButtonStyle.BaseFont(label, _locale?.Language);
        ui.AddChild(_root);
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // The hand can reach x = 1720 when the tenth card is focused at 1920 × 1080.
        _rule = ToolbarButton("Rule", -8 - RuleWidth, RuleWidth, OpenMenu);
        _rule.Draw += DrawRule;
        _extra = new Label
        {
            Name = "Extra",
            Size = new(19, 24),
            Position = new(RuleWidth - 22, 5),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _extra.AddThemeColorOverride("font_color", SortGlyphs.Gold);
        _rule.AddChild(_extra);
        // A second click on the selector dismisses the menu. Keep the toggle above it.
        _root.AddChild(_menu);
        _toggle = ToolbarButton("Toggle", -11 - ToggleWidth - RuleWidth, ToggleWidth,
            () => _apply(_preferences with { Enabled = !_preferences.Enabled }), toggleMode: true);
        _menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _menu.VisibilityChanged += () =>
        {
            _rule.QueueRedraw();
            // Compare the sorted and original hand without taking focus out of the editor.
            _toggle.FocusMode = _menu.Visible || _toggle.Disabled ? Control.FocusModeEnum.None : Control.FocusModeEnum.All;
        };
        _menu.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true })
            {
                _menu.AcceptEvent();
                CloseMenu();
            }
        };
        _picker = new SortPicker(_menu, Bind, Apply, OpenKeywordOrder, CloseMenu);
        RefreshLanguage();
        _locale?.SubscribeToLocaleChange(RefreshLanguage);

        var viewport = _root.GetViewport();
        viewport.GuiFocusChanged += OnFocus;
        OnFocus(viewport.GuiGetFocusOwner());
        _root.GetTree().ProcessFrame += RefreshLock;
        _root.TreeExiting += Disconnect;
    }

    // A drag or a keyboard step can finish in the frame that the hand locks.
    private void Apply(SortPreferences next)
    {
        if (_disposed || !_menu.IsVisibleInTree()) return;
        RefreshLock();
        if (!_toggle.Disabled && next != _preferences) _apply(next);
    }

    private void DrawRule()
    {
        var primary = _preferences.Rules[0];
        if (primary == SortRule.Keywords) SortGlyphs.Rule(_rule, primary, new(10, 24), 0.66f);
        else SortGlyphs.Arrow(_rule, new(10, 24), _preferences.IsDescending(primary),
            _rule.Disabled ? SortGlyphs.Muted : SortGlyphs.Gold);
        var center = _extra.Visible ? new Vector2(RuleWidth - 12, 34) : new Vector2(RuleWidth - 10, 24);
        float y = _menu.Visible ? 2.5f : -2.5f;
        _rule.DrawPolyline([center + new Vector2(-4, y), center - new Vector2(0, y),
            center + new Vector2(4, y)], SortGlyphs.Muted, 2, true);
    }

    internal void Update(SortPreferences preferences)
    {
        _preferences = preferences;
        _toggle.SetPressedNoSignal(preferences.Enabled);
        _picker.Update(preferences);
        if (EditingKeywords) _panel!.Update(preferences);
        RefreshStateText(ModText.For(_locale?.Language));
        _rule.QueueRedraw();
        RefreshLock();
    }

    private void RefreshLanguage()
    {
        string language = _locale?.Language ?? "eng";
        var text = ModText.For(language);
        _root.Theme = SortButtonStyle.ThemeFor(language, _baseFont);
        var keywordText = KeywordText.For(language);
        _panel?.RefreshLanguage(keywordText);
        _picker.RefreshLanguage(text, keywordText);
        RefreshStateText(text);
    }

    private void RefreshStateText(ModText text)
    {
        SortButtonStyle.SetCaption(_toggle, _preferences.Enabled ? text.SortOn : text.SortOff);
        var keywordText = KeywordText.For(_locale?.Language);
        var primary = _preferences.Rules[0];
        int additional = _preferences.Rules.Count - 1;
        if (_extra.Visible != (additional > 0))
        {
            _extra.Visible = additional > 0;
            SortButtonStyle.Apply(_rule, 18, _extra.Visible ? 22 : 16);
        }
        if (_extra.Visible) SortButtonStyle.SetCaption(_extra, $"+{additional}", 16);
        SortButtonStyle.SetCaption(_rule, text.CompactName(primary, keywordText));
        _rule.AccessibilityName = string.Join(", ", _preferences.Rules.Select(rule =>
            rule == SortRule.Keywords ? text.RuleName(rule)
            : $"{text.RuleName(rule)} {(_preferences.IsDescending(rule) ? text.Descending : text.Ascending)}"));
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
        _panel?.Hide();
        _menu.Show();
        _picker.Show(fromEditor: false);
    }

    private void ReturnToPicker()
    {
        _picker.Show(fromEditor: true);
        _panel?.Hide();
    }

    private void OpenKeywordOrder()
    {
        if (_panel == null)
        {
            _panel = new KeywordPanel(_menu, _ui, Bind, Apply, ReturnToPicker, CloseMenu);
            _panel.RefreshLanguage(KeywordText.For(_locale?.Language));
        }
        _panel.Show(_preferences);
        _picker.Hide();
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
        if (_menu.Visible && (focus == null || !_menu.IsAncestorOf(focus))) _menu.Hide();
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
            SortPage page = _panel is { Visible: true } ? _panel : _picker;
            // The game's input manager turns unhandled arrows into the same actions as the D-pad.
            if (e is InputEventKey { Echo: false, Keycode: Key.Up or Key.Down } arrow &&
                page.StepRow(button, arrow.Keycode == Key.Up ? -1 : 1))
            {
                button.AcceptEvent();
                return;
            }
            if (e.IsActionPressed("ui_cancel") || e is InputEventKey { Keycode: Key.Escape })
            {
                if (!page.CancelMove())
                {
                    if (page == _panel) ReturnToPicker();
                    else CloseMenu();
                }
            }
            else if (e.IsActionPressed("ui_up") || e.IsActionPressed("ui_down"))
                page.MoveFocus(button, 0, e.IsActionPressed("ui_up") ? -1 : 1);
            else if (e.IsActionPressed("ui_left") || e.IsActionPressed("ui_right"))
                page.MoveFocus(button, e.IsActionPressed("ui_left") ? -1 : 1, 0);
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

    private Button ToolbarButton(string name, int x, int width, Action action, bool toggleMode = false)
    {
        var button = new Button { Name = name, ClipText = true, ToggleMode = toggleMode };
        _root.AddChild(button);
        button.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        button.OffsetLeft = x;
        button.OffsetRight = x + width;
        button.OffsetTop = -372;
        button.OffsetBottom = -324;
        if (toggleMode) SortButtonStyle.Apply(button, 3, 3);
        else SortButtonStyle.Apply(button, 18, 22);
        Bind(button, action);
        return button;
    }

    private void Bind(Button button, Action action)
    {
        button.Pressed += Activate;
        button.GuiInput += e => Navigate(button, e, Activate);

        void Activate()
        {
            if (_disposed || !button.IsVisibleInTree() || button.Disabled) return;
            RefreshLock();
            if (!_toggle.Disabled) action();
            // Godot flips a mouse toggle before delivering Pressed, even if the hand just locked.
            else if (button == _toggle) _toggle.SetPressedNoSignal(_preferences.Enabled);
        }
    }

    private void Disconnect()
    {
        _disposed = true;
        _panel?.Dispose();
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
