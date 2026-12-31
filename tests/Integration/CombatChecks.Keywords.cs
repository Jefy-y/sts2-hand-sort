using Godot;
using HandSort;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Saves;

internal sealed partial class CombatChecks
{
    private static SortPreferences WithAllGroups(bool enabled, SortRule rule) =>
        new SortPreferences(enabled, rule).Move(KeywordGroup.Unplayable, 0)
            .Add(KeywordGroup.Ethereal).Add(KeywordGroup.Innate).Add(KeywordGroup.Retain)
            .Add(KeywordGroup.Sly).Add(KeywordGroup.Exhaust).Add(KeywordGroup.Eternal);

    private async Task CheckAdditionalSortModes()
    {
        // Dazed matches Unplayable and Ethereal. Apparition matches Ethereal and Exhaust.
        var dazed = _state.CreateCard<Dazed>(_player);
        var apparition = _state.CreateCard<Apparition>(_player);
        var backstab = _state.CreateCard<Backstab>(_player);
        var offering = _state.CreateCard<Offering>(_player);
        Choose(SortRule.Keywords);
        await CheckDynamicKeywords();
        await Generate(offering, backstab, apparition, dazed);
        First(offering, 4, 0);
        First(dazed, 7, 0);
        Expect(dazed, apparition, backstab, offering, _defend, _bash, _inflame);
        await CheckGroupEditor(dazed, apparition, backstab, offering);

        // Energy breaks the Other tie. Move it first and Keywords can only break cost ties.
        Configure("AddEnergy");
        Expect(dazed, apparition, backstab, offering, _inflame, _defend, _bash);
        await CheckRollingPreview(offering);
        Configure("Energy/Handle", "Keywords/Handle");
        Expect(backstab, offering, _inflame, apparition, _defend, _bash, dazed);
        Configure("Energy/Direction");
        Expect(_bash, apparition, _defend, backstab, offering, _inflame, dazed);

        Choose(SortRule.Type);
        Expect(_bash, backstab, _defend, offering, apparition, _inflame, dazed);
        Configure("Type/Direction");
        Expect(dazed, _inflame, _defend, offering, apparition, _bash, backstab);
        Configure("Type/Direction");
        Choose(SortRule.Rarity);
        Expect(_defend, _bash, _inflame, backstab, offering, apparition, dazed);
        Configure("Rarity/Direction");
        Expect(dazed, apparition, offering, _inflame, backstab, _defend, _bash);
        Configure("Rarity/Direction");
        Choose(SortRule.Energy);
        Expect(_bash, _defend, apparition, _inflame, offering, backstab, dazed);
        Check(SortPreferences.Load() == WithAllGroups(true, SortRule.Energy).Flip(SortRule.Energy),
            "removing and restoring Energy lost its direction");
        var pyre = _state.CreateCard<Pyre>(_player);
        await Generate(pyre);
        First(pyre, 8, 1);
        Expect(_bash, pyre, _defend, apparition, _inflame, offering, backstab, dazed);
        await CardPileCmd.RemoveFromCombat([pyre], false);
        await Frames(32);
        Toggle();
        Expect(_defend, _bash, _inflame, offering, backstab, apparition, dazed);
        Configure("Energy/Direction");
        Choose(SortRule.Rarity);
        Toggle();
        Check(SortPreferences.Load() == WithAllGroups(true, SortRule.Rarity), "rarity mode was not saved");
        var anger = _state.CreateCard<Anger>(_player);
        await Generate(anger);
        First(anger, 8, 2);
        Expect(_defend, _bash, anger, _inflame, backstab, offering, apparition, dazed);

        // Only Backstab and Inflame tie on both rarity and cost.
        Configure("AddEnergy", "AddType", "AddKeywords");
        Expect(_defend, _bash, anger, backstab, _inflame, offering, apparition, dazed);
        Configure("Keywords/Handle", "Rarity/Handle");
        Expect(dazed, apparition, backstab, offering, _defend, _bash, anger, _inflame);

        // Anger is the first Common. Its replacement stays in that slot as the last Basic.
        Choose(SortRule.Rarity);
        var strike = _state.CreateCard<StrikeIronclad>(_player);
        Targets.Clear();
        await CardCmd.Transform(anger, strike, CardPreviewStyle.None);
        await Frames(40);
        Expect(_defend, _bash, strike, _inflame, backstab, offering, apparition, dazed);
        Choose(SortRule.Keywords);
        // A replacement that changes slots must animate directly to its new group.
        var flick = _state.CreateCard<FlickFlack>(_player);
        Targets.Clear();
        await CardCmd.Transform(strike, flick, CardPreviewStyle.None);
        await Frames(40);
        First(flick, 8, 3);
        Expect(dazed, apparition, backstab, flick, offering, _defend, _bash, _inflame);
        Toggle();
        Expect(_defend, _bash, _inflame, offering, backstab, apparition, dazed, flick);
        Check(_pile.Cards.SequenceEqual([_defend, _bash, _inflame, offering, backstab, apparition, dazed, flick]),
            "switching sort modes changed the gameplay pile");
        // Discard would auto-play Flick-Flack because it has Sly.
        await CardPileCmd.RemoveFromCombat([offering, backstab, apparition, dazed, flick], false);
        await Frames(32);
        Choose(SortRule.Energy);
        Toggle();
        Expect(_inflame, _defend, _bash);
    }

    private async Task CheckRollingPreview(CardModel offering)
    {
        // The card has no sort key until its cost is revealed, but its keyword is visible.
        var panel = OpenKeywordOrder();
        var holder = _hand.GetCardHolder(offering)!;
        holder.CardNode!.PlayRandomizeCostAnim();
        _hand.ForceRefreshCardIndices();
        Check(panel.GetNode<Label>("Exhaust/Count").Text == "1 card" &&
            holder.GetNode<Label>("HandSortGroup").Text == "Exhaust",
            "rolling energy hid the card's keyword or changed its group");
        CloseKeywordOrder();
        await Frames(45);
    }

    private async Task CheckDynamicKeywords()
    {
        // Only Unplayable is active. Shiv's Exhaust and Dazed's Ethereal have no priority.
        var dazed = _state.CreateCard<Dazed>(_player);
        var shiv = _state.CreateCard<Shiv>(_player);
        await Generate(dazed, shiv);
        First(shiv, 5, 3);
        Expect(_defend, _bash, _inflame, shiv, dazed);
        await CardPileCmd.RemoveFromCombat([dazed], false);
        await Frames(32);
        var panel = OpenKeywordOrder();
        Click(panel, "AddRetain");
        Check(SortPreferences.Load().Groups.SequenceEqual([KeywordGroup.Retain, KeywordGroup.Other, KeywordGroup.Unplayable]),
            "adding Retain changed the order of Other and Unplayable");
        await Frames(3);
        RefreshAndExpect(_defend, _bash, _inflame, shiv);
        CheckRetainCounts(panel, false);

        // Only newer builds expose the explicit notification and the modifier form of Phantom Blades.
        if (typeof(CardModel).GetMethod("InvokeKeywordsChanged", Type.EmptyTypes) is { } changed)
            await CheckEffectiveKeywords(shiv, panel, changed.CreateDelegate<Action>(shiv));

        // Direct changes must refresh without a forced layout, even while only counts are visible.
        foreach (bool sorting in new[] { true, false })
        {
            if (!sorting) Toggle();
            shiv.AddKeyword(CardKeyword.Retain);
            await Frames(4);
            if (sorting) Expect(shiv, _defend, _bash, _inflame);
            else Expect(_defend, _bash, _inflame, shiv);
            CheckRetainCounts(panel, true);
            shiv.RemoveKeyword(CardKeyword.Retain);
            await Frames(4);
            Expect(_defend, _bash, _inflame, shiv);
            CheckRetainCounts(panel, false);
        }
        Toggle();
        Click(panel, "Retain/Remove");
        Click(panel, "Unplayable/Remove");
        foreach (var group in WithAllGroups(true, SortRule.Keywords).Groups)
            if (group != KeywordGroup.Other) Click(panel, $"Add{group}");
        CloseKeywordOrder();
        await CardPileCmd.RemoveFromCombat([shiv], false);
        await Frames(32);
    }

    private async Task CheckEffectiveKeywords(CardModel shiv, Control panel, Action notify)
    {
        // Phantom Blades changes Shiv's effective keywords without touching its local set.
        // Check the first layout before a deferred combat update can correct the order.
        var power = ModelDb.Power<PhantomBladesPower>().ToMutable();
        power.ApplyInternal(_player.Creature, 1, false);
        Check(shiv.Keywords.Contains(CardKeyword.Retain), "Phantom Blades did not give Shiv Retain");
        RefreshAndExpect(shiv, _defend, _bash, _inflame);
        CheckRetainCounts(panel, true);
        power.RemoveInternal();
        RefreshAndExpect(_defend, _bash, _inflame, shiv);
        CheckRetainCounts(panel, false);
        await Frames(5);

        // A modifier can also notify the hand without changing any tracked power.
        var getter = AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.Keywords));
        CombatScene.Fixture.Patch(getter, postfix: new HarmonyMethod(typeof(CombatChecks), nameof(RetainShivs)));
        try
        {
            notify();
            await Frames(4);
            Expect(shiv, _defend, _bash, _inflame);
            CheckRetainCounts(panel, true);
            Check(_hand.GetCardHolder(shiv)!.GetNode<Label>("HandSortGroup").Text == "Retain",
                "the explicit keyword notification did not update the label");
            Toggle();
        }
        finally { CombatScene.Fixture.Unpatch(getter, HarmonyPatchType.Postfix, CombatScene.Fixture.Id); }
        notify();
        await Frames(4);
        CheckRetainCounts(panel, false);
        Toggle();
    }

    // Simulate a modifier that changes the effective keyword set without editing the card or power stacks.
    private static void RetainShivs(CardModel __instance, ref IReadOnlySet<CardKeyword> __result)
    {
        if (__instance is Shiv) __result = new HashSet<CardKeyword>(__result) { CardKeyword.Retain };
    }

    private static void CheckRetainCounts(Control panel, bool retained)
    {
        string retain = panel.GetNode<Label>("Retain/Count").Text;
        string other = panel.GetNode<Label>("Other/Count").Text;
        Check((retain, other) == (retained ? ("1 card", "3 cards") : ("0 cards", "4 cards")),
            $"incorrect counts for Retain ({retain}) and Other ({other})");
    }

    private async Task CheckGroupEditor(CardModel dazed, CardModel apparition, CardModel backstab, CardModel offering)
    {
        var settings = SaveManager.Instance.PrefsSave;
        bool originalIndices = settings.ShowCardIndices;
        settings.ShowCardIndices = true;
        _hand.ForceRefreshCardIndices();
        var index = _hand.GetCardHolder(dazed)!.GetNode<Label>("HandIndex");
        var panel = OpenKeywordOrder();
        Check(!panel.HasNode("Other/Remove"), "Other cards can be removed");
        Group("Unplayable", dazed);
        Group("Ethereal", apparition);
        Group("Innate", backstab);
        Group("Exhaust", offering);
        Group("Other", _defend, _bash, _inflame);
        Check(index.Text == "1", "group preview displaced the first shortcut");

        // Three cards now match Exhaust first, so they return to their original relative order.
        Click(panel, "Exhaust/Handle");
        Click(panel, "Unplayable/Handle");
        Expect(offering, backstab, apparition, dazed, _defend, _bash, _inflame);
        Group("Exhaust", offering, backstab, apparition);
        Group("Ethereal");
        Group("Innate");
        Click(panel, "Other/Handle");
        Click(panel, "Unplayable/Handle");
        Expect(offering, backstab, apparition, _defend, _bash, _inflame, dazed);
        var marker = _hand.GetCardHolder(dazed)!.GetNode<Label>("HandSortGroup");
        Check(marker.GetThemeColor("font_color") == SortGlyphs.Gold,
            "moving Other past a group did not update the marker color");
        Check(index.Text == "7", "shortcut did not follow Dazed");
        settings.ShowCardIndices = false;
        _hand.ForceRefreshCardIndices();
        Check(!index.Visible, "group preview revealed a hidden shortcut");
        Group("Unplayable", dazed);

        // Even after Other, a named match takes precedence over the fallback.
        Click(panel, "Unplayable/Remove");
        Group("Ethereal", dazed);
        Group("Other", _defend, _bash, _inflame);
        Click(panel, "AddUnplayable");
        Expect(offering, backstab, apparition, dazed, _defend, _bash, _inflame);
        Group("Unplayable", dazed);

        // With only Other left, all cards tie and every named group can be added again.
        var allGroups = WithAllGroups(true, SortRule.Keywords);
        var named = allGroups.Groups.Where(group => group != KeywordGroup.Other);
        foreach (var name in named) Click(panel, $"{name}/Remove");
        Expect(_defend, _bash, _inflame, offering, backstab, apparition, dazed);
        Group("Other", _defend, _bash, _inflame, offering, backstab, apparition, dazed);
        foreach (var name in named) Click(panel, $"Add{name}");
        Check(SortPreferences.Load() == allGroups, "group order did not restore");

        await ClickSort(enabled: false);
        Expect(_defend, _bash, _inflame, offering, backstab, apparition, dazed);
        NoLabels();
        Click(panel, "Unplayable/Remove");
        Check(panel.GetNode<Label>("Ethereal/Count").Text == "2 cards", "counts stopped updating while off");
        Click(panel, "AddUnplayable");
        Click(panel, "Unplayable/Handle");
        Click(panel, "Ethereal/Handle");
        Check(panel.GetNode<Label>("Ethereal/Count").Text == "1 card" &&
            panel.GetNode<Label>("Unplayable/Count").Text == "1 card", "counts missed a reorder while off");
        Expect(_defend, _bash, _inflame, offering, backstab, apparition, dazed);
        NoLabels();
        await ClickSort(enabled: true);
        Expect(dazed, apparition, backstab, offering, _defend, _bash, _inflame);
        Group("Unplayable", dazed);
        Group("Ethereal", apparition);
        CardCmd.ApplySingleTurnSly(_bash);
        CardCmd.ApplySingleTurnRetain(_defend);
        await Frames(6);
        Expect(dazed, apparition, backstab, _defend, _bash, offering, _inflame);
        Group("Sly", _bash);
        Group("Retain", _defend);
        Group("Other", _inflame);
        _defend.EndOfTurnCleanup();
        _bash.EndOfTurnCleanup();
        RefreshAndExpect(dazed, apparition, backstab, offering, _defend, _bash, _inflame);
        Group("Other", _defend, _bash, _inflame);
        Click(panel, "Done");
        NoLabels();
        Click(_ui, "HandSort/Menu/Picker/Close");
        settings.ShowCardIndices = originalIndices;
        _hand.ForceRefreshCardIndices();

        async Task ClickSort(bool enabled)
        {
            // A mouse press changes focus before the button emits Pressed on release.
            var point = _toggle.GetGlobalRect().GetCenter();
            _tree.Root.PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
            MouseButtonAt(point, true);
            await Frames(1);
            bool stayedOpen = panel.IsVisibleInTree();
            MouseButtonAt(point, false);
            await Frames(2);
            Check(_toggle.ButtonPressed == enabled, "mouse click did not toggle sorting");
            Check(stayedOpen && panel.IsVisibleInTree(), "clicking Sort closed the keyword editor");
        }

        void Group(string name, params CardModel[] cards)
        {
            var count = panel.GetNode<Label>($"{name}/Count");
            string expected = cards.Length == 1 ? "1 card" : $"{cards.Length} cards";
            Check(count.IsVisibleInTree() && count.Text == expected, $"{name} expected {expected}, got {count.Text}");
            foreach (var card in cards)
            {
                var label = _hand.GetCardHolder(card)!.GetNode<Label>("HandSortGroup");
                Check(label.IsVisibleInTree() && label.MouseFilter == Control.MouseFilterEnum.Ignore &&
                    label.Text == (name == "Other" ? "Others" : name), $"incorrect {name} preview on {card.Id.Entry}");
            }
        }

        void NoLabels() => Check(_hand.ActiveHolders.All(h =>
            h.GetNodeOrNull<Label>("HandSortGroup")?.IsVisibleInTree() != true), "stale keyword preview");
    }

    private static SortPreferences RestartPreferences =>
        new SortPreferences(true, SortRule.Energy, SortRule.Keywords) { BlockWhileSorting = true }
            .Flip(SortRule.Energy).Add(KeywordGroup.Innate).Add(KeywordGroup.Retain);

    private void SetRestartPreferences()
    {
        Configure("AddKeywords", "Energy/Direction", "BlockWhileSorting");
        var panel = OpenKeywordOrder();
        foreach (var name in new[] { "Ethereal", "Sly", "Exhaust", "Eternal" })
            Click(panel, $"{name}/Remove");
        Click(panel, "Unplayable/Handle");
        Click(panel, "Other/Handle");
        CloseKeywordOrder();
        Check(SortPreferences.Load() == RestartPreferences, "failed to save both rules and the custom group order");
    }

    private async Task CheckKeywordOrder()
    {
        // The restored order is Innate, Retain, Other cards, Unplayable.
        _bash.EnergyCost.SetThisTurn(1);
        RefreshAndExpect(_inflame, _defend, _bash);
        _bash.AddKeyword(CardKeyword.Innate);
        RefreshAndExpect(_inflame, _bash, _defend);
        _bash.EnergyCost.SetThisTurn(2);
        RefreshAndExpect(_inflame, _defend, _bash);
        Configure("Keywords/Handle", "Energy/Handle");
        Expect(_bash, _inflame, _defend);
        _bash.RemoveKeyword(CardKeyword.Innate);
        RefreshAndExpect(_inflame, _defend, _bash);

        CardCmd.Enchant<Steady>(_defend, 1);
        await Frames(3);
        Expect(_defend, _inflame, _bash);
        var apparition = _state.CreateCard<Apparition>(_player);
        var dazed = _state.CreateCard<Dazed>(_player);
        await Generate(apparition, dazed);
        First(apparition, 4, 2);
        First(dazed, 5, 4);
        Expect(_defend, _inflame, apparition, _bash, dazed);
        var panel = OpenKeywordOrder();
        Click(panel, "AddEthereal");
        Expect(_defend, apparition, dazed, _inflame, _bash);
        Click(panel, "Retain/Handle");
        Click(panel, "Other/Handle");
        Click(panel, "AddExhaust");
        Click(panel, "Exhaust/Handle");
        Click(panel, "Unplayable/Handle");
        Click(panel, "AddSly");
        Click(panel, "AddEternal");
        CloseKeywordOrder();
        Expect(apparition, dazed, _inflame, _bash, _defend);

        // The replacement loses Ethereal, so its first matching group is now Exhaust at the end.
        var offering = _state.CreateCard<Offering>(_player);
        Targets.Clear();
        await CardCmd.Transform(apparition, offering, CardPreviewStyle.None);
        await Frames(40);
        First(offering, 5, 4);
        Expect(dazed, _inflame, _bash, _defend, offering);
        Toggle();
        Expect(_defend, _bash, _inflame, offering, dazed);
        Check(_pile.Cards.SequenceEqual([_defend, _bash, _inflame, offering, dazed]),
            "keyword order changed the gameplay pile");
        await CardCmd.Discard(_context, offering);
        await CardCmd.Discard(_context, dazed);
        await Frames(30);
        Toggle();
        Expect(_inflame, _bash, _defend);

        _defend.AddKeyword(CardKeyword.Innate);
        RefreshAndExpect(_defend, _inflame, _bash);
        _defend.RemoveKeyword(CardKeyword.Innate);
        _defend.RemoveKeyword(CardKeyword.Retain);
        RefreshAndExpect(_inflame, _defend, _bash);
        _inflame.AddKeyword(CardKeyword.Exhaust);
        RefreshAndExpect(_defend, _bash, _inflame);
        _inflame.RemoveKeyword(CardKeyword.Exhaust);
        _bash.AddKeyword(CardKeyword.Eternal);
        RefreshAndExpect(_bash, _inflame, _defend);
        _bash.RemoveKeyword(CardKeyword.Eternal);
        RefreshAndExpect(_inflame, _defend, _bash);

        // These flags are shown on the card but do not modify its keyword collection.
        CardCmd.ApplySingleTurnRetain(_inflame);
        await Frames(3);
        Expect(_defend, _bash, _inflame);
        CardCmd.ApplySingleTurnSly(_bash);
        await Frames(3);
        Expect(_bash, _defend, _inflame);
        Choose(SortRule.Energy);
        Expect(_inflame, _defend, _bash);
        _bash.EndOfTurnCleanup();
        _inflame.EndOfTurnCleanup();
        RefreshAndExpect(_inflame, _defend, _bash);
    }
}
