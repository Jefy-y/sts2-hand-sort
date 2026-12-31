using Godot;
using HandSort;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

internal sealed partial class CombatChecks
{
    private static readonly Dictionary<CardModel, Vector2> Targets = new(ReferenceEqualityComparer.Instance);
    private readonly SceneTree _tree;
    private readonly NCombatUi _ui;
    private readonly CombatState _state;
    private readonly Player _player, _peer;
    private readonly NPlayerHand _hand;
    private readonly CardPile _pile;
    private readonly Button _toggle;
    private readonly CardModel _defend, _bash, _inflame, _strike;
    private readonly CardModel _peerDefend, _peerStrike;
    private readonly ThrowingPlayerChoiceContext _context;
    private readonly StringName[] _keys;

    private CombatChecks(SceneTree tree, string language)
    {
        _tree = tree;
        (_ui, _state, _player, _peer) = CombatScene.Create(tree, language);
        _hand = _ui.Hand;
        _pile = _player.PlayerCombatState!.Hand;
        _toggle = _ui.GetNode<Button>("HandSort/Toggle");
        _defend = _state.CreateCard<DefendIronclad>(_player);
        _bash = _state.CreateCard<Bash>(_player);
        _inflame = _state.CreateCard<Inflame>(_player);
        _strike = _state.CreateCard<StrikeIronclad>(_player);
        _inflame.EnergyCost.SetThisCombat(0);
        _peerDefend = _state.CreateCard<DefendSilent>(_peer);
        _peerStrike = _state.CreateCard<StrikeSilent>(_peer);
        _peer.PlayerCombatState!.Hand.AddInternal(_peerDefend, -1, true);
        _peer.PlayerCombatState.Hand.AddInternal(_peerStrike, -1, true);
        _context = new ThrowingPlayerChoiceContext();
        _keys = (StringName[])AccessTools.Field(typeof(NPlayerHand), "_selectCardShortcuts").GetValue(_hand)!;
        foreach (var key in _keys)
            if (!InputMap.HasAction(key)) InputMap.AddAction(key);
    }

    // Observe the first target, including any brief move toward an incorrect slot.
    private static void RecordTarget(NHandCardHolder __instance, Vector2 __0)
    {
        if (__instance.CardModel is { } card) Targets.TryAdd(card, __0);
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Combat check failed: " + message);
    }

    internal static async Task Run(SceneTree tree)
    {
        CombatScene.Fixture.Patch(AccessTools.Method(typeof(NHandCardHolder), "SetTargetPosition"),
            prefix: new HarmonyMethod(typeof(CombatChecks), nameof(RecordTarget)));
        bool restart = System.Environment.GetEnvironmentVariable("HAND_SORT_RESTART") == "1";
        var combat = new CombatChecks(tree, restart ? "kor" : "eng");
        try
        {
            await combat.DealOpeningHand();
            if (restart)
            {
                await combat.CheckRestart();
                await combat.CheckSelectedTransformation(); // Sorting off.
                await combat.CheckReshuffleDraw();
                return;
            }

            combat.CheckFirstLaunch();
            combat.CheckRuleIcons();
            combat.CheckControllerFocus();
            await combat.CheckAdditionalSortModes();
            await combat.CheckSelectedTransformation(); // Sorting on.
            await combat.CheckLanguages();
            await combat.CheckUnrelatedChild();
            combat.CheckSilentCostChange();
            combat.CheckPowerSurcharge();
            combat.CheckFreeAttack();
            combat.CheckKeywordCost();
            combat.CheckPeerDiscount();
            await combat.CheckVoidForm();
            await combat.CheckHistoryDiscount();
            await combat.CheckRandomizedCost();
            await combat.CheckShortcutAndDragCancellation();
            await combat.CheckQueuedPlayCancellation();
            await combat.CheckUpgrade();
            await combat.CheckGeneratedStrike();
            var offering = await combat.CheckTransformation();
            await combat.CheckBatchDrawAndSelection(offering);
            await combat.CheckRetainAndExtraTurns();
            await combat.CheckStableTies();
            combat.SetRestartPreferences();
            await combat.CheckHudReplacement();
        }
        finally
        {
            await CombatScene.Close(tree);
        }
    }

    private async Task DealOpeningHand()
    {
        await Frames(55);
        await Generate(_defend, _bash, _inflame);
    }

    private void CheckFirstLaunch()
    {
        Expect(_defend, _bash, _inflame);
        var rule = _ui.GetNode<Button>("HandSort/Rule");
        CheckCombatStyle(rule);
        Check(_toggle is { Text: "Sort off", ButtonPressed: false } && rule.Text.StartsWith("Type"), "first launch defaults");
        Choose(SortRule.Energy);
        Expect(_defend, _bash, _inflame);
        Check(SortPreferences.Load() == new SortPreferences(false, SortRule.Energy), "rule not saved while off");
        Toggle();
        Expect(_inflame, _defend, _bash);
        Check(SortPreferences.Load() == new SortPreferences(true, SortRule.Energy), "sort state not saved");
    }

    private void CheckRuleIcons()
    {
        var picker = _ui.GetNode<Control>("HandSort/Menu/Picker");
        Texture2D Icon(string row)
        {
            var icon = picker.GetNodeOrNull<TextureRect>($"{row}/Icon");
            Check(icon?.Texture != null && icon.Size == new Vector2(22, 22) &&
                icon.MouseFilter == Control.MouseFilterEnum.Ignore, $"missing or incorrectly configured icon on {row}");
            return icon!.Texture;
        }

        foreach (var rule in Enum.GetValues<SortRule>())
            Check(Icon(rule.ToString()) == Icon($"Add{rule}"), $"adding {rule} changed its icon");
        Check(Icon("Type").ResourcePath == "res://images/packed/card_library/type_sort_other.png", "Other card icon");
        Check(Icon("Energy").ResourcePath == _player.Character.CardPool.EnergyIconPath, "local character's energy orb");
        Check(Icon("Rarity").ResourcePath == "res://images/ui/reward_screen/reward_icon_rare.png", "rare card icon");
        var quill = GD.Load<Image>("res://images/packed/common_ui/cursor_quill.png");
        using var keywords = Icon("Keywords").GetImage();
        Check(keywords.GetData().SequenceEqual(quill.GetData()), "quill cursor texture");

        // Older game versions don't have the Fool. Exercise every pool the loaded game provides.
        foreach (var character in ModelDb.AllCharacters)
        {
            var pool = character.CardPool;
            var icon = SortTheme.RuleIcon(SortRule.Energy, pool.EnergyColorName);
            Check(icon?.ResourcePath == pool.EnergyIconPath, $"wrong energy orb for {character.Id}");
        }
        foreach (string? prefix in new string?[] { null, "missing_character" })
        {
            var icon = SortTheme.RuleIcon(SortRule.Energy, prefix);
            Check(icon?.ResourcePath == EnergyIconHelper.GetPath("colorless"), "missing energy orb did not use colorless");
        }
    }

    private void CheckCombatStyle(Button rule)
    {
        var endTurn = _ui.EndTurnButton;
        var frame = endTurn.GetNode<TextureRect>("Visuals/Image").Texture;
        var label = endTurn.GetNode<Label>("Visuals/Label");
        foreach (var button in new[] { _toggle, rule })
        {
            Check(button.GetThemeStylebox("normal") is StyleBoxTexture box && box.Texture == frame,
                $"{button.Name} does not use the combat button frame");
            Check(button.GetThemeConstant("outline_size") > 0 &&
                button.GetThemeColor("font_outline_color") == label.GetThemeColor("font_outline_color"),
                $"{button.Name} lacks the combat text outline");
        }
        Check(_toggle.GetThemeStylebox("normal") is StyleBoxTexture off &&
            _toggle.GetThemeStylebox("pressed") is StyleBoxTexture on && off.ModulateColor != on.ModulateColor,
            "Sort on and Sort off have the same tint");
    }

    private async Task CheckUpgrade()
    {
        await CardCmd.Discard(_context, _bash);
        await CardCmd.Discard(_context, _inflame);
        await CardPileCmd.Add(_bash, PileType.Hand);
        await CardPileCmd.Add(_inflame, PileType.Hand);
        await Frames(20);
        Expect(_defend, _bash, _inflame);
        Choose(SortRule.Type);
        Toggle();
        await Select(true, _bash);
        CardCmd.Upgrade(_bash, CardPreviewStyle.None);
        await Frames(8);
        Expect(_bash, _defend, _inflame);
        Toggle();
        Expect(_defend, _inflame, _bash); // The preview appends Bash even though it stays second in the pile.
        await CardCmd.Discard(_context, _inflame);
        await CardPileCmd.Add(_inflame, PileType.Hand);
        await Frames(12);
        Expect(_defend, _bash, _inflame);
    }

    private async Task CheckGeneratedStrike()
    {
        Toggle();
        await Generate(_strike);
        First(_strike, 4, 1);
        Expect(_bash, _strike, _defend, _inflame);
        Choose(SortRule.Energy);
        Expect(_inflame, _defend, _strike, _bash);
    }

    private async Task CheckSelectedTransformation()
    {
        // BEGONE! selects a card first. Selection moves the same card node into a new holder.
        var strike = _state.CreateCard<StrikeIronclad>(_player);
        await Generate(strike);
        await Select(false, strike);
        var minion = _state.CreateCard<MinionStrike>(_player);
        CardCmd.Upgrade(minion, CardPreviewStyle.HorizontalLayout);
        await CardCmd.Transform(strike, minion, CardPreviewStyle.HorizontalLayout);
        await Frames(40);
        Check(_pile.Cards.SequenceEqual([_defend, _bash, _inflame, minion]) &&
            _hand.GetCardHolder(minion)?.CardNode?.Model == minion, "selected card did not finish transforming");
        await CardCmd.Discard(_context, minion);
        await Frames(32);
    }

    private async Task<CardModel> CheckTransformation()
    {
        Choose(SortRule.Type);
        Expect(_bash, _strike, _defend, _inflame);
        var offering = _state.CreateCard<Offering>(_player);
        Targets.Clear();
        await CardCmd.Transform(_bash, offering, CardPreviewStyle.None);
        await Frames(40);
        First(offering, 4, 2);
        Expect(_strike, _defend, offering, _inflame);
        Choose(SortRule.Energy);
        Expect(offering, _inflame, _defend, _strike);
        Check(_pile.Cards.SequenceEqual([_defend, offering, _inflame, _strike]),
            "sorted display changed the gameplay hand");
        Toggle();
        Expect(_defend, offering, _inflame, _strike);
        Check(_peer.PlayerCombatState!.Hand.Cards.SequenceEqual([_peerDefend, _peerStrike]),
            "changed the other player's hand");
        return offering;
    }

    private async Task CheckBatchDrawAndSelection(CardModel offering)
    {
        var batch = Enumerable.Range(0, 6).Select(i => i % 2 == 0
            ? (CardModel)_state.CreateCard<DefendIronclad>(_player) : _state.CreateCard<Anger>(_player)).ToArray();
        foreach (var card in batch) _player.PlayerCombatState!.DrawPile.AddInternal(card, 0, true);
        Toggle();
        Targets.Clear();
        var drawing = CardPileCmd.Draw(_context, 6, _player, false);
        await Frames(1);
        var incoming = (NHandCardHolder)_hand.GetCardHolder(batch[^1])!;
        var start = incoming.Position;
        await Frames(2);
        var destination = Targets[batch[^1]];
        Check(incoming.Position.DistanceTo(destination) < start.DistanceTo(destination) &&
            !incoming.Position.IsEqualApprox(destination), "draw did not animate toward its sorted slot");
        var drawn = (await drawing).ToArray();
        await Frames(45);
        Check(drawn.Length == 6, "incomplete batch draw");
        Expect(offering, _inflame, drawn[0], drawn[2], drawn[4], _defend, _strike, drawn[1], drawn[3], drawn[5]);
        int[] slots = [2, 5, 3, 7, 4, 9];
        for (int i = 0; i < drawn.Length; i++) First(drawn[i], 5 + i, slots[i]);

        // The last shortcut is still number ten, even with eleven children in the container.
        var extra = new Control();
        _hand.CardHolderContainer.AddChild(extra);
        try
        {
            _hand.CardHolderContainer.MoveChild(extra, 1);
            Configure("AddKeywords");
            OpenKeywordOrder();
            await Frames(40);
            var marker = _hand.ActiveHolders[^1].GetNode<Label>("HandSortGroup");
            var right = marker.GetGlobalTransform() * new Vector2(marker.Size.X, 0);
            Check(right.X < _ui.EndTurnButton.GlobalPosition.X,
                $"the final group label reaches over End Turn at {right}");
            CloseKeywordOrder();
            Configure("Keywords/Remove");
            await Frames(35);
            await CancelShortcut(9);
            Check(extra.GetIndex() == 1, "shortcut moved a non-card");
            await CheckTenthMouseDrag();
            Check(extra.GetIndex() == 1, "mouse drag moved a non-card");
        }
        finally
        {
            extra.Free();
        }

        Configure("BlockWhileSorting", "Energy/Direction");
        CheckBlockedPick("while the hand switches direction");
        await Select(false, _strike, offering); // A selection prompt still accepts number keys.
        Configure("Energy/Direction", "BlockWhileSorting");
        Check(_pile.Cards.SequenceEqual([_defend, offering, _inflame, _strike, .. drawn]), "selection changed the pile");
    }

    private async Task CheckRetainAndExtraTurns()
    {
        CardCmd.ApplySingleTurnRetain(_inflame);
        CardCmd.ApplySingleTurnRetain(_defend);
        var manager = CombatManager.Instance;
        var turn = AccessTools.Field(typeof(CombatManager), "_turnState").GetValue(manager);
        var choice = new HookPlayerChoiceContext(_player, _player.NetId, GameActionType.Combat);
        await (Task)AccessTools.Method(typeof(CombatManager), "FlushPlayerHand").Invoke(manager, [turn, _player, choice])!;
        await Frames(30);
        Expect(_inflame, _defend);
        var extras = (List<Player>)AccessTools.Property(turn!.GetType(), "PlayersTakingExtraTurn").GetValue(turn)!;
        extras.Add(_peer);
        await Frames(3);
        Check(_toggle.Disabled, "controls enabled during another player's extra turn");
        Toggle();
        Expect(_inflame, _defend);
        extras.Add(_player);
        await Frames(3);
        Check(!_toggle.Disabled, "controls still locked during the local player's extra turn");
        extras.Clear();
        Toggle();
        Expect(_defend, _inflame);
        Check(SortPreferences.Load() == WithAllGroups(false, SortRule.Energy), "off state not saved");
        Toggle();
    }

    private async Task CheckStableTies()
    {
        await CardCmd.Discard(_context, _inflame);
        var second = _state.CreateCard<DefendIronclad>(_player);
        var third = _state.CreateCard<DefendIronclad>(_player);
        var strike = _state.CreateCard<StrikeIronclad>(_player);
        var pyre = _state.CreateCard<Pyre>(_player);
        var uppercut = _state.CreateCard<Uppercut>(_player);
        await Generate(second, third, strike, pyre, uppercut);
        Expect(_defend, second, third, strike, pyre, uppercut);
        Configure("Energy/Direction");
        Expect(pyre, uppercut, _defend, second, third, strike);
        Configure("AddType");
        Expect(uppercut, pyre, strike, _defend, second, third);
        Configure("Type/Direction");
        Expect(pyre, uppercut, _defend, second, third, strike);
        Configure("Energy/Direction");
        Expect(_defend, second, third, strike, pyre, uppercut);
        Configure("Type/Direction", "Type/Remove");

        // Type can move Uppercut while its cost is rolling. The discount cannot move it past Strike.
        uppercut.EnergyCost.SetThisTurn(0);
        _hand.GetCardHolder(uppercut)!.CardNode!.PlayRandomizeCostAnim();
        Choose(SortRule.Type);
        Expect(strike, uppercut, _defend, second, third, pyre);
        await Frames(45);
        Expect(strike, uppercut, _defend, second, third, pyre);
        Configure("Type/Direction");
        Expect(pyre, _defend, second, third, strike, uppercut);
        Configure("Type/Direction");
        uppercut.EnergyCost.SetThisTurn(1);
        RefreshAndExpect(strike, uppercut, _defend, second, third, pyre);

        Toggle();
        Expect(_defend, second, third, strike, pyre, uppercut);
        Check(_pile.Cards.SequenceEqual([_defend, second, third, strike, pyre, uppercut]),
            "switching modes changed the gameplay hand");
        Choose(SortRule.Energy);
        Toggle();
    }

    private async Task CheckHudReplacement()
    {
        // A new HUD may activate before the previous room leaves the tree.
        var next = GD.Load<PackedScene>("res://scenes/combat/combat_ui.tscn").Instantiate<NCombatUi>();
        _ui.GetParent().AddChild(next);
        next.Activate(_state);
        Check(!_ui.HasNode("HandSort"), "previous HUD still has its control");
        _ui.Free();
        await Frames(3);
        var rule = next.GetNode<Button>("HandSort/Rule");
        Check(next.GetNodeOrNull<Button>("HandSort/Toggle") is { Text: "Sort on", ButtonPressed: true } &&
            rule.Text == "Energy" && rule.GetNode<Label>("Extra").Text == "+1" &&
            rule.AccessibilityName.Contains(ModText.For("eng").Descending), "lost preferences or control on HUD change");
        LocManager.Instance.SetLanguage("zht");
        await Frames(2);
        Check(next.GetNode<Button>("HandSort/Toggle").Text == ModText.For("zht").SortOn,
            "replacement HUD did not receive the locale change");
        AccessTools.Method(typeof(NCombatUi), "OnCombatEnded").Invoke(next, [null]);
        Check(!next.HasNode("HandSort"), "control still present while awaiting rewards");
        next.Deactivate();
        Check(!next.HasNode("HandSort"), "control still present after leaving combat");
    }

    private async Task Select(bool upgrade, params CardModel[] selected)
    {
        var prefs = new CardSelectorPrefs(upgrade ? CardSelectorPrefs.UpgradeSelectionPrompt :
            CardSelectorPrefs.DiscardSelectionPrompt, selected.Length);
        var request = _hand.SelectCards(prefs, _ => true, null,
            upgrade ? NPlayerHand.Mode.UpgradeSelect : NPlayerHand.Mode.SimpleSelect);
        await Frames(6);
        Check(_toggle.Disabled && _hand.IsInCardSelection, "unlocked during selection");
        foreach (var card in selected)
        {
            Press(_hand.ActiveHolders.ToList().FindIndex(holder => holder.CardModel == card));
            await Frames(4);
        }
        if (!request.IsCompleted)
            AccessTools.Method(typeof(NPlayerHand), "OnSelectModeConfirmButtonPressed").Invoke(_hand, [null]);
        var result = await request;
        await Frames(42);
        Check(result.SequenceEqual(selected) && !_toggle.Disabled, "selection or unlock");
    }

    private void Toggle() => _toggle.EmitSignal(BaseButton.SignalName.Pressed);

    private static void Click(Control page, string name)
    {
        var button = page.GetNode<Button>(name);
        Check(button.IsVisibleInTree() && !button.Disabled, $"unavailable control {page.Name}/{name}");
        button.EmitSignal(BaseButton.SignalName.Pressed);
    }

    private Control OpenPicker()
    {
        var menu = _ui.GetNode<Control>("HandSort/Menu");
        if (!menu.Visible) Click(_ui, "HandSort/Rule");
        var picker = menu.GetNode<Control>("Picker");
        Check(picker.IsVisibleInTree(), "sort picker did not open");
        return picker;
    }

    private void Configure(params string[] actions)
    {
        var picker = OpenPicker();
        foreach (var action in actions) Click(picker, action);
        Click(picker, "Close");
    }

    private void Choose(SortRule rule)
    {
        var picker = OpenPicker();
        var active = SortPreferences.Load().Rules;
        if (!active.Contains(rule)) Click(picker, $"Add{rule}");
        foreach (var key in active)
            if (key != rule) Click(picker, $"{key}/Remove");
        Check(SortPreferences.Load().Rules.SequenceEqual([rule]), $"failed to choose {rule} alone");
        Click(picker, "Close");
    }

    private Control OpenKeywordOrder()
    {
        Click(OpenPicker(), "Keywords/Edit");
        var panel = _ui.GetNode<Control>("HandSort/Menu/KeywordOrder");
        Check(panel.IsVisibleInTree(), "keyword order did not open");
        return panel;
    }

    private void CloseKeywordOrder()
    {
        Click(_ui, "HandSort/Menu/KeywordOrder/Done");
        Click(_ui, "HandSort/Menu/Picker/Close");
    }

    private void Press(int index) => _hand._UnhandledInput(new InputEventAction { Action = _keys[index], Pressed = true });

    private void Expect(params CardModel[] cards)
    {
        var actual = _hand.ActiveHolders.Select(h => h.CardModel!).ToArray();
        string Names(CardModel[] models) => string.Join(" ", models.Select(m => m.Id.Entry));
        Check(actual.SequenceEqual(cards), $"expected {Names(cards)}, got {Names(actual)}");
    }

    private static void First(CardModel card, int count, int index) =>
        Check(Targets.TryGetValue(card, out var target) && target.IsEqualApprox(HandPosHelper.GetPosition(count, index)),
            $"first target of {card.Id.Entry} expected slot {index + 1}, got {target}");

    private async Task Generate(params CardModel[] cards)
    {
        Targets.Clear();
        await CardPileCmd.AddGeneratedCardsToCombat(cards, PileType.Hand, _player, CardPilePosition.Bottom);
        await Frames(32);
    }

    private async Task Frames(int count)
    {
        while (count-- > 0) await _tree.ToSignal(_tree, SceneTree.SignalName.ProcessFrame);
    }
}
