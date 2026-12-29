using Godot;
using HandSort;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

internal static class ControlChecks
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

    internal static void Run()
    {
        var viewport = new SubViewport { Size = new(1920, 1080) };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(viewport);
        var ui = new TestUi { Size = viewport.Size };
        var hand = new NPlayerHand();
        try
        {
            viewport.AddChild(ui);
            var holders = new Control { FocusMode = Control.FocusModeEnum.All };
            int plays = 0;
            var card = new TestHolder
            {
                FocusMode = Control.FocusModeEnum.All,
                FocusNeighborBottom = ".",
                Position = new(900, 800),
                Size = new(200, 250)
            };
            card.GuiInput += input => { if (input is InputEventMouseButton { Pressed: true }) plays++; };
            ui.AddChild(holders);
            holders.AddChild(card);
            typeof(NCombatUi).GetProperty(nameof(NCombatUi.Hand))!.SetValue(ui, hand);
            typeof(NPlayerHand).GetProperty(nameof(NPlayerHand.CardHolderContainer))!.SetValue(hand, holders);

            bool safe = true;
            int toggles = 0;
            var changes = new List<SortRule>();
            using var control = new SortControl(ui, () => toggles++, changes.Add, () => safe);
            control.Update(false, SortRule.Type);
            Check(ui.HasNode("HandSort"), "missing combat control");
            var toggle = ui.GetNode<Button>("HandSort/Toggle");
            var rule = ui.GetNode<Button>("HandSort/Rule");
            var sortRect = toggle.GetGlobalRect();
            var ruleRect = rule.GetGlobalRect();
            Check(toggle.ToggleMode && !toggle.ButtonPressed && toggle.Text == "Sort off" && rule.Text.Contains("Type") &&
                toggle.TooltipText.Length > 0 && rule.TooltipText.Length > 0, "initial labels and tips");
            Check(!sortRect.Intersects(ruleRect) && sortRect.Position.X > 1720 &&
                ruleRect.End.X <= 1920 && ruleRect.End.Y < 780, "overlaps the rightmost card or exhaust pile");
            Click(sortRect.GetCenter());
            Check(toggles == 1 && changes.Count == 0, "mouse toggle fired the wrong action");
            control.Update(true, SortRule.Type);
            Check(toggle.ButtonPressed && toggle.Text == "Sort on" && toggle.GetGlobalRect() == sortRect,
                "active button state or position");

            var unrelated = new Button { FocusNeighborBottom = "." };
            holders.AddChild(unrelated);
            unrelated.GrabFocus();
            Press("ui_down");
            Check(unrelated.HasFocus(), "stole Down from an unrelated button in the hand");
            unrelated.Free();

            card.GrabFocus();
            Press("ui_down");
            Check(toggle.HasFocus(), "can't enter sort control from a hand card");
            Press("ui_select");
            Check(toggles == 2, "controller toggle");
            control.Update(false, SortRule.Type);
            Check(!toggle.ButtonPressed && toggle.Text == "Sort off", "controller left sorting on");
            Press("ui_right");
            Check(rule.HasFocus(), "can't reach rule selector");
            Press("ui_select");
            Check(!rule.HasFocus(), "selector did not take focus");
            // NInputManager maps the controller action to ui_down in _UnhandledInput.
            Check(!Press("controller_d_pad_down"), "blocked raw controller input before mapping");
            Check(Press("mega_select_card_1"), "leaked a hand shortcut");
            Press("ui_down");
            Check(Press("ui_cancel") && rule.HasFocus() && changes.Count == 0,
                "cancel leaked, changed rule or lost focus");
            Press("ui_select");
            Press("ui_down");
            Press("ui_select");
            Check(rule.HasFocus() && changes.SequenceEqual([SortRule.Energy]) && toggles == 2, "choose while off");
            control.Update(false, SortRule.Energy);
            Check(rule.Text.Contains("Energy") && rule.GetGlobalRect() == ruleRect, "selector moved or lost its rule");
            Press("ui_up");
            Check(card.HasFocus(), "couldn't return to the hand");

            var menu = ui.GetNode<Control>("HandSort/Menu");
            void LockMenu()
            {
                Press("ui_down");
                Press("ui_right");
                Press("ui_select");
                Check(menu.Visible, "couldn't reopen selector from the hand");
                SetSafe(false);
                Check(!menu.Visible && toggle.Disabled, "queued play left menu active");
            }

            void SetSafe(bool value)
            {
                safe = value;
                control.Update(false, SortRule.Energy);
            }

            LockMenu();
            SetSafe(true);
            Check(card.HasFocus(), "queued play lost controller focus");
            LockMenu();
            var other = new Button();
            ui.AddChild(other);
            other.GrabFocus();
            SetSafe(true);
            Check(other.HasFocus(), "unlock stole focus from another control");
            card.GrabFocus();
            LockMenu();
            other.GrabFocus();
            other.ReleaseFocus();
            SetSafe(true);
            Check(viewport.GuiGetFocusOwner() == null, "restored focus after another control took it");
            card.GrabFocus();
            LockMenu();
            card.Hide();
            SetSafe(true);
            Check(holders.HasFocus(), "missing hand fallback after the focused card left");
            card.Show();

            Click(ruleRect.GetCenter());
            SetSafe(false);
            SetSafe(true);
            Check(viewport.GuiGetFocusOwner() == null, "mouse-only interaction focused the hand");

            Click(ruleRect.GetCenter());
            Check(menu.Visible, "mouse could not open selector");
            Click(card.GetGlobalRect().GetCenter());
            Check(!menu.Visible && plays == 0, "outside click reached the hand");

            Click(ruleRect.GetCenter());
            card.GrabFocus();
            Check(!menu.Visible, "focus returned to gameplay with the menu open");
            Click(ruleRect.GetCenter());
            Press("ui_up");
            safe = false;
            Press("ui_select");
            Check(changes.Count == 1, "unsafe rule change");
            control.Update(false, SortRule.Energy);
            Check(toggle.Disabled && rule.Disabled && !menu.Visible, "unsafe menu left open");
            Click(sortRect.GetCenter());
            Check(toggles == 2, "unsafe toggle");
            SetSafe(true);
            Check(!rule.Disabled && !toggle.Disabled, "still disabled after unlocking");
            // A play can lock the hand between a mouse press and release within the same frame.
            var point = sortRect.GetCenter();
            viewport.PushInput(new InputEventMouseMotion { Position = point }, true);
            viewport.PushInput(new InputEventMouseButton { Position = point, ButtonIndex = MouseButton.Left, Pressed = true }, true);
            safe = false;
            viewport.PushInput(new InputEventMouseButton { Position = point, ButtonIndex = MouseButton.Left, Pressed = false }, true);
            Check(toggles == 2 && toggle.Disabled && !toggle.ButtonPressed && toggle.Text == "Sort off",
                "rejected release changed the toggle state");
            SetSafe(true);
            toggle.GrabFocus();
            Press("ui_accept");
            Check(toggles == 3, "overlapping accept actions toggled twice");
            control.Dispose();
            toggle.EmitSignal(BaseButton.SignalName.Pressed);
            Check(toggles == 3, "queued press reached a disposed control");
            Check(!ui.HasNode("HandSort"), "retained UI after teardown");
            card.GrabFocus();
            Press("ui_down");
            Check(card.HasFocus(), "retained hand input handler after teardown");
            using var next = new SortControl(ui, () => toggles++, changes.Add, () => safe);
            next.Update(true, SortRule.Energy);
            Press("ui_down");
            Press("ui_select");
            Check(toggles == 4, "second fight did not have exactly one control");
            viewport.RemoveChild(ui);
            ui.Free();
        }
        finally
        {
            viewport.Free();
            hand.Free();
        }

        bool Press(string action)
        {
            viewport.PushInput(new InputEventAction { Action = action, Pressed = true }, true);
            bool handled = viewport.IsInputHandled();
            viewport.PushInput(new InputEventAction { Action = action, Pressed = false }, true);
            return handled;
        }

        void Click(Vector2 point)
        {
            viewport.PushInput(new InputEventMouseMotion { Position = point }, true);
            foreach (bool down in new[] { true, false })
                viewport.PushInput(new InputEventMouseButton { Position = point, ButtonIndex = MouseButton.Left, Pressed = down }, true);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"HandSort UI failed: {message}.");
    }
}
