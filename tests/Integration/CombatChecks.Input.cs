using Godot;
using HandSort;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Saves;

internal sealed partial class CombatChecks
{
    private void CheckControllerFocus()
    {
        var manager = NControllerManager.Instance!;
        var input = AccessTools.Property(typeof(NControllerManager), "InputType");
        var previous = manager.InputType;
        try
        {
            var rule = _ui.GetNode<Button>("HandSort/Rule").GetGlobalRect().GetCenter();
            MouseButtonAt(rule, true);
            MouseButtonAt(rule, false);
            var picker = _ui.GetNode<Control>("HandSort/Menu/Picker");
            CheckSwitch(picker.GetNode<Button>("Energy/Handle"), InputType.Controller);
            Click(picker, "AddKeywords");
            var editor = OpenKeywordOrder();
            CheckSwitch(editor.GetNode<Button>("Other/Handle"), InputType.KeyboardOnlyMode);
            CloseKeywordOrder();
            Configure("Keywords/Remove");
        }
        finally
        {
            input.SetValue(manager, previous);
        }

        void CheckSwitch(Button handle, InputType mode)
        {
            Check(handle.HasFocus() && handle.GetThemeStylebox("focus") is StyleBoxEmpty,
                $"mouse opened {handle.GetPath()} with a focus outline");
            // The game redirects focus before notifying listeners of an input change.
            input.SetValue(manager, mode);
            ActiveScreenContext.Instance.FocusOnDefaultControl();
            manager.EmitSignal(NControllerManager.SignalName.ControllerDetected);
            Check(handle.IsVisibleInTree() && handle.HasFocus() && handle.GetThemeStylebox("focus") is StyleBoxFlat,
                $"entering {mode} lost the menu or its visible focus");
            Input.ParseInputEvent(new InputEventMouseMotion { Relative = new Vector2(-2000, -2000) });
            Input.FlushBufferedEvents();
            Check(handle.GetThemeStylebox("focus") is StyleBoxFlat, "cursor warp hid controller focus");
            input.SetValue(manager, InputType.MouseAndKeyboard);
            _tree.Root.GuiReleaseFocus();
            manager.EmitSignal(NControllerManager.SignalName.MouseDetected);
            Check(handle.IsVisibleInTree() && handle.HasFocus() && handle.GetThemeStylebox("focus") is StyleBoxEmpty,
                $"returning from {mode} lost the menu or left the outline visible");
        }
    }

    private async Task CheckUnrelatedChild()
    {
        var container = _hand.CardHolderContainer;
        var extra = new Control();
        container.AddChild(extra);
        try
        {
            container.MoveChild(extra, 1);
            Toggle();
            ExpectWithExtra(_defend, _bash, _inflame);
            Toggle();
            ExpectWithExtra(_inflame, _defend, _bash);
            Choose(SortRule.Type);
            ExpectWithExtra(_bash, _defend, _inflame);
            Toggle();
            ExpectWithExtra(_defend, _bash, _inflame);
            Choose(SortRule.Energy);
            Toggle();
            ExpectWithExtra(_inflame, _defend, _bash);
            var middle = _hand.ActiveHolders[1];
            middle.EmitSignal(NHandCardHolder.SignalName.HolderFocused, middle);
            Check(_hand.DefaultFocusedControl == middle, "focus remembered a child index instead of the card slot");
            middle.EmitSignal(NHandCardHolder.SignalName.HolderUnfocused, middle);
            var first = _hand.ActiveHolders[0];
            first.Hide();
            middle.EmitSignal(NHandCardHolder.SignalName.HolderFocused, middle);
            Check(_hand.DefaultFocusedControl == middle, "focus counted a hidden card");
            middle.EmitSignal(NHandCardHolder.SignalName.HolderUnfocused, middle);
            first.Show();
            await CancelShortcut(0);
            ExpectWithExtra(_inflame, _defend, _bash);
            await CheckDrawDuringDrag(extra);
            await CancelShortcut(2);
            Toggle();
            ExpectWithExtra(_defend, _bash, _inflame);
            await CancelShortcut(0);
            ExpectWithExtra(_defend, _bash, _inflame);
            Toggle();
            ExpectWithExtra(_inflame, _defend, _bash);
        }
        finally
        {
            extra.Free();
        }

        void ExpectWithExtra(params CardModel[] cards)
        {
            Expect(cards);
            Check(container.GetChild(1) == extra, "sorting moved an unrelated hand control");
        }
    }

    private async Task CheckDrawDuringDrag(Control extra)
    {
        var incoming = _state.CreateCard<Anger>(_player);
        _player.PlayerCombatState!.DrawPile.AddInternal(incoming, 0, true);
        var held = _hand.ActiveHolders[0];
        Press(0);
        await Frames(2);
        Check(_toggle.Disabled, "expected an active drag");
        await CardPileCmd.Draw(_context, 1, _player, false);
        Check(_hand.InCardPlay && held.GetParent() == _hand, "draw returned a card with the checkbox off");
        _hand.CancelAllCardPlay();
        await Frames(30);
        Expect(_inflame, incoming, _defend, _bash);
        Check(extra.GetIndex() == 1, "a draw during drag displaced an unrelated hand control");
        Toggle();
        Expect(_defend, _bash, _inflame, incoming);
        Check(extra.GetIndex() == 1, "restoring after a draw displaced an unrelated hand control");
        // Discard from the end so the native removal cannot shift the control at index 1.
        await CardCmd.Discard(_context, incoming);
        await Frames(32);
        Toggle();
        Expect(_inflame, _defend, _bash);
        Check(extra.GetIndex() == 1, "sorting after a discard displaced an unrelated hand control");
    }

    private async Task CancelShortcut(int slot)
    {
        var holder = _hand.ActiveHolders[slot];
        Press(slot);
        await Frames(2);
        Check(holder.GetParent() == _hand && _toggle.Disabled, $"shortcut for slot {slot + 1} missed its card");
        _hand.CancelAllCardPlay();
        await Frames(30);
        Check(_hand.ActiveHolders[slot] == holder, $"cancel failed to restore slot {slot + 1}");
    }

    private async Task CheckShortcutAndDragCancellation()
    {
        foreach (var labels in new[] { true, false })
        {
            SaveManager.Instance.PrefsSave.ShowCardIndices = labels;
            _hand.ForceRefreshCardIndices();
            var holder = (NHandCardHolder)_hand.GetCardHolder(_bash)!;
            var label = (Label)AccessTools.Field(typeof(NHandCardHolder), "_handIndexLabel").GetValue(holder)!;
            Check(label.Visible == labels && label.Text == "3", "shortcut label on Bash");
            Press(2);
            await Frames(2);
            Check(_toggle.Disabled && holder.GetParent() == _hand, "dragged the wrong card or left Sort enabled");
            Targets.Clear();
            _hand.CancelAllCardPlay();
            First(_bash, 3, 2);
            await Frames(30);
        }
    }

    private async Task CheckQueuedPlayCancellation()
    {
        Configure("BlockWhileSorting");
        var action = new PlayCardAction(_bash, _state.Enemies[0]);
        _ui.PlayQueue.OnLocalCardPlayed(action, _hand.GetCardHolder(_bash)!, _bash);
        await Frames(15);
        Check(_toggle.Disabled, "controls enabled with a queued play");
        var anger = _state.CreateCard<Anger>(_player);
        await Generate(anger);
        Expect(_inflame, anger, _defend);
        First(anger, 3, 1);
        Check(_ui.PlayQueue.GetChildCount() > 0, "sorting cancelled a queued play");
        _ui.PlayQueue.RemoveCardFromQueueForCancellation(action);
        await Frames(35);
        await CardCmd.Discard(_context, anger);
        await Frames(35);
        Configure("BlockWhileSorting");
        Toggle();
        Expect(_defend, _inflame, _bash); // A cancelled queue appends Bash in the native view.
    }

    private async Task CheckTenthMouseDrag()
    {
        var holders = _hand.ActiveHolders.ToArray();
        var last = holders[9];
        var move = await DragToCenter(last);
        int slot = (int)AccessTools.Field(typeof(NPlayerHand), "_draggedHolderIndex").GetValue(_hand)!;
        Check(slot == 9, "mouse drag counted a non-card");
        Targets.Clear();
        _hand.CancelAllCardPlay();
        First(last.CardModel!, 10, 9);
        MouseButtonAt(move, false);
        await Frames(45);
        Check(!_hand.InCardPlay && !_toggle.Disabled, "mouse cancellation left the hand locked");
        Check(_hand.ActiveHolders.SequenceEqual(holders), "mouse cancellation changed the sorted order");
    }

    private async Task<Vector2> DragToCenter(NHandCardHolder holder)
    {
        var root = _tree.Root;
        var point = new Vector2(holder.GlobalPosition.X, root.GetVisibleRect().End.Y - 90);
        root.PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
        await Frames(18);
        Check(root.GuiGetHoveredControl() == holder.Hitbox, "mouse missed the intended card");
        MouseButtonAt(point, true);
        await Frames(4);
        Check(_hand.InCardPlay && holder.GetParent() == _hand && _toggle.Disabled, "mouse dragged the wrong card");

        var move = root.GetVisibleRect().GetCenter();
        root.PushInput(new InputEventMouseMotion
        {
            Position = move,
            GlobalPosition = move,
            ButtonMask = MouseButtonMask.Left
        }, true);
        await Frames(3);
        return move;
    }

    private void MouseButtonAt(Vector2 position, bool pressed) => _tree.Root.PushInput(new InputEventMouseButton
    {
        Position = position,
        GlobalPosition = position,
        ButtonIndex = MouseButton.Left,
        Pressed = pressed
    }, true);
}
