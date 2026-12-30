using Godot;
using HandSort;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

internal sealed partial class CombatChecks
{
    private async Task CheckReshuffleDraw()
    {
        Choose(SortRule.Type);
        var backflip = _state.CreateCard<Backflip>(_player);
        await Generate(backflip);
        Toggle();
        Expect(_bash, _defend, backflip, _inflame);
        Configure("BlockWhileSorting");
        CheckBlockedPick("when the checkbox is enabled during a sort");
        await Frames(5);
        CheckBlockedPick("while reordering the hand by type");
        await Frames(18);
        await CheckShortcutSwitch(); // Slots are clear before the final pixels of easing.
        await PlayBackflip(backflip);

        Check(_pile.Cards.Count == 5 && !_pile.Cards.Contains(backflip), "incomplete Backflip draw");
        var first = _pile.Cards[3];
        var second = _pile.Cards[4];
        First(first, 4, 1);
        First(second, 5, 2);
        Expect(_bash, first, second, _defend, _inflame);
        await CancelShortcut(0);
        Toggle();
        Expect(_defend, _bash, _inflame, first, second);
        await CancelShortcut(1);
        Toggle();
        await Frames(65);
        await CheckHeldCardDuringDraw();
        await CheckDiscardWhileSorted();
        await CheckMouseDragDuringShuffle();
        await CheckControllerReturn();
        await CheckSingleSurvivor();
        await CheckRapidPlay();
        await CheckHeldLastCard();
        await CheckRightmostChanges();
        await CheckStandaloneShuffle();
    }

    private async Task CheckShortcutSwitch()
    {
        var first = _hand.ActiveHolders[0];
        var second = _hand.ActiveHolders[1];
        first.EmitSignal(NHandCardHolder.SignalName.HolderFocused, first);
        Press(0);
        await Frames(3);
        Check(first.GetParent() == _hand, "hover blocked a shortcut");
        Press(1);
        await Frames(3);
        Check(second.GetParent() == _hand, "switching between held cards was blocked");
        _hand.CancelAllCardPlay();
        first.EmitSignal(NHandCardHolder.SignalName.HolderUnfocused, first);
        await Frames(30);
    }

    private async Task PlayBackflip(Backflip backflip)
    {
        // Backflip reshuffles two cheaper Attacks. Both should land just after Bash.
        var state = _player.PlayerCombatState!;
        state.DrawPile.Clear(false);
        state.DiscardPile.Clear(false);
        state.DiscardPile.AddInternal(_state.CreateCard<Anger>(_player), -1, false);
        state.DiscardPile.AddInternal(_strike, -1, false);
        SaveManager.Instance.Progress.MarkFtueAsComplete("shuffle_ftue");
        var run = RunManager.Instance;
        if (run.CombatReplayWriter != null) run.CombatReplayWriter.IsEnabled = false;
        run.ActionQueueSynchronizer.SetCombatState(ActionSynchronizerCombatState.PlayPhase);
        run.ActionExecutor.Unpause();
        Targets.Clear();
        var play = new PlayCardAction(backflip, null);
        run.ActionQueueSynchronizer.RequestEnqueue(play);
        bool shuffled = false, firstDraw = false, lastDraw = false;
        while (!play.CompletionTask.IsCompleted)
        {
            await Frames(1);
            if (_pile.Cards.Contains(backflip)) continue;
            if (!shuffled && state.DrawPile.Cards.Count == 2 && _pile.Cards.Count == 3)
            {
                CheckBlockedPick("reshuffling before the first draw");
                shuffled = true;
            }
            if (!firstDraw && _pile.Cards.Count == 4)
            {
                CheckBlockedPick("between the two draws");
                firstDraw = true;
            }
            if (!lastDraw && _pile.Cards.Count == 5)
            {
                CheckBlockedPick("while the last drawn card is moving");
                lastDraw = true;
            }
        }
        await play.CompletionTask;
        if (play.Exception != null) throw play.Exception;
        Check(shuffled && firstDraw && lastDraw, "missed a Backflip draw phase");
        await Frames(65);
    }

    private async Task CheckHeldCardDuringDraw()
    {
        var state = _player.PlayerCombatState!;
        var energy = state.Energy;
        var holder = _hand.GetCardHolder(_defend)!;
        Press(3);
        await Frames(3);
        Check(_hand.InCardPlay && holder.GetParent() == _hand, "could not pick Defend before a draw");

        var point = _tree.Root.GetVisibleRect().GetCenter();
        _tree.Root.PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
        await Frames(2);
        // One card is immediately available. The second requires a mid-draw reshuffle.
        state.DiscardPile.Clear(false);
        state.DrawPile.AddInternal(_state.CreateCard<Anger>(_player), 0, true);
        state.DiscardPile.AddInternal(_state.CreateCard<StrikeIronclad>(_player), -1, false);
        var draw = CardPileCmd.Draw(_context, 2, _player, false);
        Check(holder.GetParent() == _hand.CardHolderContainer, "draw did not immediately return Defend");
        await Frames(2);
        Check(!_hand.InCardPlay && holder.GetParent() == _hand.CardHolderContainer &&
            HandHooks.Awaiting(_hand).Count == 0 && _ui.PlayQueue.GetChildCount() == 0,
            "returning a held card left a pending play");
        while (!draw.IsCompleted && state.DiscardPile.Cards.Count > 0) await Frames(1);
        Check(_pile.Cards.Count == 6 && state.DrawPile.Cards.Count == 1, "missed mid-draw shuffle");
        CheckBlockedPick("during the mid-draw shuffle");
        await ClickToPlay();
        await draw;
        await Frames(65);
        Check(state.Energy == energy && _pile.Cards.Contains(_defend), "a held card played during sorting");
        Press(5);
        await Frames(3);
        Check(_hand.InCardPlay && holder.GetParent() == _hand, "could not pick the returned card");
        await ClickToPlay();
        await Frames(65);
        Check(state.Energy == energy - 1 && !_pile.Cards.Contains(_defend), "could not play Defend after sorting");

        async Task ClickToPlay()
        {
            foreach (bool pressed in new[] { true, false })
            {
                MouseButtonAt(point, pressed);
                await Frames(2);
            }
        }
    }

    private async Task CheckDiscardWhileSorted()
    {
        var second = _hand.ActiveHolders[1];
        var discard = CardCmd.Discard(_context, _bash);
        while (!discard.IsCompleted && _hand.ActiveHolders[0] != second) await Frames(1);
        Check(_hand.ActiveHolders[0] == second, "discard did not renumber the remaining cards");
        CheckBlockedPick("while a discard shifts already sorted cards");
        await discard;
        await Frames(45);
        await CancelShortcut(0);
    }

    private async Task CheckMouseDragDuringShuffle()
    {
        var state = _player.PlayerCombatState!;
        Check(state.DrawPile.IsEmpty && !state.DiscardPile.IsEmpty, "expected to shuffle before drawing");
        var holder = _hand.ActiveHolders[^1];
        Check(holder.CardModel == _inflame, "expected Inflame in the last slot");
        var point = await DragToCenter(holder);
        var draw = CardPileCmd.Draw(_context, 1, _player, false);
        Check(holder.GetParent() == _hand.CardHolderContainer, "shuffle did not immediately cancel the drag");
        MouseButtonAt(point, false);
        await draw;
        await Frames(45);
        Check(!_hand.InCardPlay && _pile.Cards.Contains(_inflame), "mouse release played the returned card");
        await CancelShortcut(0);
    }

    private async Task CheckControllerReturn()
    {
        var holder = _hand.ActiveHolders[^1];
        foreach (var action in new[] { MegaInput.select, MegaInput.cancel, MegaInput.pauseAndBack, MegaInput.topPanel })
            if (!InputMap.HasAction(action)) InputMap.AddAction(action);
        var manager = NControllerManager.Instance!;
        var input = AccessTools.Property(typeof(NControllerManager), "InputType");
        var previous = manager.InputType;
        input.SetValue(manager, InputType.Controller);
        try
        {
            void Pick() => holder.EmitSignal(NHandCardHolder.SignalName.Pressed, holder);
            Pick();
            await Frames(3);
            Check(_hand.InCardPlay && HandHooks.CurrentPlay(_hand) is NControllerCardPlay &&
                holder.GetParent() == _hand, "could not pick up Inflame with a controller");
            _player.PlayerCombatState!.DrawPile.AddInternal(_state.CreateCard<Anger>(_player), 0, true);
            var draw = CardPileCmd.Draw(_context, 1, _player, false);
            Check(holder.GetParent() == _hand.CardHolderContainer, "draw did not cancel controller play");
            // A confirmation can arrive before the game frees the cancelled play node.
            _tree.Root.PushInput(new InputEventAction { Action = MegaInput.select, Pressed = true }, true);
            await Frames(3);
            Check(!_hand.InCardPlay && _ui.PlayQueue.GetChildCount() == 0 && _pile.Cards.Contains(_inflame),
                "confirmed a cancelled controller play");
            Pick();
            await Frames(2);
            Check(!_hand.InCardPlay, "controller picked a card during the draw");
            await draw;
            await Frames(45);
            Check(_pile.Cards.Contains(_inflame), "controller played the returned card");
            Pick();
            await Frames(3);
            Check(_hand.InCardPlay && holder.GetParent() == _hand, "controller did not recover after sorting");
            _hand.CancelAllCardPlay();
            await Frames(30);
        }
        finally { input.SetValue(manager, previous); }
    }

    private async Task CheckSingleSurvivor()
    {
        await CardCmd.Discard(_context, _pile.Cards.Where(c => c != _bash && c != _inflame).ToArray());
        await Frames(40);
        Expect(_bash, _inflame);
        var last = _hand.ActiveHolders[1];
        var discard = CardCmd.Discard(_context, _bash);
        while (!discard.IsCompleted && _hand.ActiveHolders.Count > 1) await Frames(1);
        await Frames(2);
        Check(MathF.Abs(last.Position.X - last.TargetPosition.X) > 50, "missed the last card sliding to center");
        CheckBlockedPick("while the last card moves from slot 2 to slot 1");
        await discard;
        await Frames(45);
        await CancelShortcut(0);
    }

    private async Task CheckRapidPlay()
    {
        foreach (bool quick in new[] { true, false })
        {
            var defend = _state.CreateCard<DefendIronclad>(_player);
            defend.EnergyCost.SetThisCombat(0);
            await Generate(defend);
            Expect(defend, _inflame);
            var point = _tree.Root.GetVisibleRect().GetCenter();
            _tree.Root.PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
            Press(0);
            await Frames(quick ? 1 : 18);
            MouseButtonAt(point, true);
            await Frames(1);
            MouseButtonAt(point, false);
            await Frames(1);
            Check(!_hand.InCardPlay && !_pile.Cards.Contains(defend), "first play did not commit");
            if (quick) CheckBlockedPick("while the second card takes the played card's shortcut");
            else await CancelShortcut(0); // Already centered before the first play committed.
            await Frames(45);
            Expect(_inflame);
        }
    }

    private async Task CheckHeldLastCard()
    {
        var first = _state.CreateCard<Anger>(_player);
        var second = _state.CreateCard<DefendIronclad>(_player);
        await Generate(first, second);
        Expect(first, second, _inflame);
        var held = _hand.ActiveHolders[2];
        Press(2);
        await Frames(3);
        Check(held.GetParent() == _hand, "could not pick up the last card");

        // The first visible card keeps its number, but the held card loses slot 3.
        var discard = CardCmd.Discard(_context, second);
        while (!discard.IsCompleted && _hand.GetCardHolder(second) != null) await Frames(1);
        Check(held.GetParent() == _hand.CardHolderContainer, "discard left the card held beyond the end of the hand");
        Press(0);
        await Frames(2);
        Check(!_hand.InCardPlay, "shortcut picked another card during the return");
        await discard;
        await Frames(45);
        Expect(first, _inflame);
        await CancelShortcut(1);
    }

    private async Task CheckRightmostChanges()
    {
        // The left card keeps shortcut 1 while the fan closes and reopens.
        var first = _hand.ActiveHolders[0];
        var discard = CardCmd.Discard(_context, _inflame);
        while (!discard.IsCompleted && _hand.ActiveHolders.Count > 1) await Frames(1);
        await Frames(2);
        CheckBlockedPick("while removing the rightmost card");
        await discard;
        await Frames(40);
        await CancelShortcut(0);

        var add = Generate(_state.CreateCard<Inflame>(_player));
        while (!add.IsCompleted && _hand.ActiveHolders.Count < 2) await Frames(1);
        await Frames(2);
        Check(_hand.ActiveHolders[0] == first, "appending a Power displaced the first card");
        CheckBlockedPick("while generating the rightmost card");
        await add;
        await CancelShortcut(1);
    }

    private async Task CheckStandaloneShuffle()
    {
        // Some effects shuffle before asking for a choice, outside the draw command.
        var hand = _hand.ActiveHolders.ToArray();
        Press(1);
        await Frames(3);
        Check(hand[1].GetParent() == _hand, "could not hold a card before a standalone shuffle");
        var shuffle = CardPileCmd.Shuffle(_context, _player);
        Check(hand[1].GetParent() == _hand.CardHolderContainer, "standalone shuffle left a card held");
        await Frames(3);
        Check(!shuffle.IsCompleted, "missed the standalone shuffle");
        CheckBlockedPick("during a standalone shuffle");
        await shuffle;
        await Frames(40);
        Check(_hand.ActiveHolders.SequenceEqual(hand), "standalone shuffle changed the hand");
        await Select(false, hand[0].CardModel!);
        await CancelShortcut(1);
    }

    private void CheckBlockedPick(string phase)
    {
        Check(HandHooks.CanPlay(_hand), $"the game itself blocked play {phase}");
        Press(0);
        Check(!_hand.InCardPlay && HandHooks.Awaiting(_hand).Count == 0, $"shortcut picked a card {phase}");
        var holder = _hand.ActiveHolders[0];
        holder.EmitSignal(NHandCardHolder.SignalName.HolderMouseClicked, holder);
        Check(!_hand.InCardPlay && HandHooks.Awaiting(_hand).Count == 0, $"click picked a card {phase}");
    }
}
