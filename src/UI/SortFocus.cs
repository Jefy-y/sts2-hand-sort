using Godot;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace HandSort;

// Keep logical focus for shortcuts and cancellation. Mouse use only hides the outline.
internal sealed class SortFocus : IDisposable
{
    private readonly Control _menu;
    private readonly Window _window;
    private readonly NControllerManager? _controller;
    private readonly StyleBoxEmpty _noOutline = new();
    private InputType? _inputType;
    private Button? _focused;
    private bool _visible;

    internal SortFocus(Control menu, NControllerManager? controller)
    {
        _menu = menu;
        _window = menu.GetWindow();
        _controller = controller;
        if (controller == null) return;
        _inputType = controller.InputType;
        controller.ControllerDetected += InputChanged;
        controller.MouseDetected += InputChanged;
    }

    // The game changes InputType and focuses the hand or releases focus before it signals us.
    internal bool SwitchingInput => _controller?.InputType != _inputType;

    private void InputChanged()
    {
        _inputType = _controller!.InputType;
        if (_menu.IsVisibleInTree() && _focused is { Disabled: false } && !_focused.HasFocus())
            _focused.GrabFocus();
        if (_controller.IsUsingDirectionalNavigation) Show();
        else Hide();
    }

    internal void Follow(Button? button)
    {
        if (_focused == button) return;
        // Tab can enter from outside the toolbar. A mouse press hides focus in the same event.
        bool entering = _focused == null;
        if (!_visible) _focused?.RemoveThemeStyleboxOverride("focus");
        _focused = button;
        if (button == null) Hide();
        else if (entering || _controller?.IsUsingDirectionalNavigation == true) Show();
        else if (!_visible) button.AddThemeStyleboxOverride("focus", _noOutline);
    }

    internal void Show()
    {
        if (_visible || _focused == null) return;
        _visible = true;
        _focused.RemoveThemeStyleboxOverride("focus");
        _window.WindowInput += OnWindowInput;
    }

    internal void Hide()
    {
        if (!_visible) return;
        _visible = false;
        _window.WindowInput -= OnWindowInput;
        _focused?.AddThemeStyleboxOverride("focus", _noOutline);
    }

    private void OnWindowInput(InputEvent input)
    {
        // In directional mode the game filters out cursor warps before emitting MouseDetected.
        if (input is InputEventMouseButton { Pressed: true } ||
            input is InputEventMouseMotion motion && motion.Relative != Vector2.Zero &&
            _controller?.IsUsingDirectionalNavigation != true)
            Hide();
    }

    public void Dispose()
    {
        Follow(null);
        if (_controller == null || !GodotObject.IsInstanceValid(_controller)) return;
        _controller.ControllerDetected -= InputChanged;
        _controller.MouseDetected -= InputChanged;
    }
}
