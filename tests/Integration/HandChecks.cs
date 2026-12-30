using System.Runtime.CompilerServices;
using Godot;
using HandSort;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

// Use game nodes in a real scene tree, without loading combat artwork or the player's saves.
internal static class HandChecks
{
    private static int _costReads;

    private static void CountCostRead() => _costReads++;

    private sealed partial class Hand : NPlayerHand
    {
        public override void _EnterTree() { }
        public override void _Ready() { }
        public override void _ExitTree() { }
    }

    private sealed partial class Holder : NHandCardHolder
    {
        public override void _Ready() { }
        public override void _ExitTree() { }
    }

    private static void SetCard(Holder holder, CardType type, int cost, bool x = false)
    {
        // ModelDb and card assets aren't initialized in this scene. Fill the actual model fields
        // read by the game's type and energy getters, including its negative no-cost sentinel.
        var model = (CardModel)RuntimeHelpers.GetUninitializedObject(typeof(StrikeIronclad));
        AccessTools.Field(typeof(CardModel), "<Type>k__BackingField").SetValue(model, type);
        AccessTools.Field(typeof(CardModel), "_energyCost").SetValue(model, new CardEnergyCost(model, cost, x));
        var node = holder.CardNode ?? new NCard();
        AccessTools.Field(typeof(NCard), "_model").SetValue(node, model);
        AccessTools.Field(typeof(NCard), "_visibility").SetValue(node, ModelVisibility.Visible);
        AccessTools.Property(typeof(NCardHolder), "CardNode").SetValue(holder, node);
    }

    internal static void Run(SceneTree tree)
    {
        var getCost = AccessTools.Method(typeof(CardEnergyCost), nameof(CardEnergyCost.GetWithModifiers));
        CombatScene.Fixture.Patch(getCost, prefix: new HarmonyMethod(typeof(HandChecks), nameof(CountCostRead)));
        var hand = new Hand();
        var container = new Control();
        AccessTools.Property(typeof(NPlayerHand), "CardHolderContainer").SetValue(hand, container);
        hand.AddChild(container);
        tree.Root.AddChild(hand);
        var holders = new List<Holder>();
        using var view = new HandView(hand);

        Holder Add(string id, CardType type, int amount, bool x = false)
        {
            var holder = new Holder { Name = id };
            holders.Add(holder);
            SetCard(holder, type, amount, x);
            container.AddChild(holder);
            return holder;
        }

        void Expect(SortRule? rule, string expected, bool descending = false)
        {
            var preferences = rule is { } active ? new SortPreferences(true, active) : default;
            if (descending) preferences = preferences.Flip(preferences.Rules[0]);
            ExpectRows(preferences, expected);
        }

        void ExpectRows(SortPreferences preferences, string expected)
        {
            view.Arrange(preferences);
            var actual = string.Concat(hand.ActiveHolders.Select(h => h.Name.ToString()));
            if (actual != expected)
                throw new InvalidOperationException($"Expected {string.Join(", ", preferences.Rules)} hand {expected}, got {actual}.");
        }

        try
        {
            const SortRule type = SortRule.Type, energy = SortRule.Energy;
            var a = Add("A", CardType.Skill, 1);
            var b = Add("B", CardType.Attack, 2);
            var c = Add("C", CardType.Power, 0);
            Expect(type, "BAC");
            _costReads = 0;
            Expect(energy, "CAB");
            if (_costReads == 0) throw new InvalidOperationException("Energy sort did not read card costs.");
            _costReads = 0;
            Expect(energy, "CAB");
            if (_costReads != 0) throw new InvalidOperationException("Unchanged layout recalculated energy costs.");
            container.MoveChild(b, 0);
            Expect(energy, "CAB");

            // A sibling inserted by another mod must keep its own slot while cards cross it.
            var decoration = new Control();
            container.AddChild(decoration);
            container.MoveChild(decoration, 1);
            Expect(null, "ABC");
            if (decoration.GetIndex() != 1) throw new InvalidOperationException("Restoring moved a non-card.");
            _costReads = 0;
            Expect(type, "BAC");
            if (decoration.GetIndex() != 1) throw new InvalidOperationException("Sorting moved a non-card.");
            var d = Add("D", CardType.Attack, 1);
            Expect(type, "BDAC");
            Expect(type, "BDAC");
            if (_costReads != 0) throw new InvalidOperationException("Type sort read card costs.");
            var byTypeAndCost = new SortPreferences(true, type, energy);
            ExpectRows(byTypeAndCost, "DBAC");
            if (_costReads == 0) throw new InvalidOperationException("Secondary Energy did not read costs.");
            _costReads = 0;
            ExpectRows(new SortPreferences(true, type).Add(energy), "DBAC");
            if (_costReads != 0) throw new InvalidOperationException("Equivalent rows invalidated an unchanged layout.");
            HandHooks.BaseCost(b.CardModel!.EnergyCost) = 1;
            ExpectRows(byTypeAndCost, "BDAC");
            HandHooks.BaseCost(b.CardModel.EnergyCost) = 2;
            ExpectRows(byTypeAndCost, "DBAC");
            ExpectRows(byTypeAndCost.Flip(energy), "BDAC");
            ExpectRows(byTypeAndCost.Move(energy, 0), "CDAB");
            Expect(energy, "CADB");
            if (decoration.GetIndex() != 1) throw new InvalidOperationException("Drawing moved a non-card.");
            decoration.Free();
            SetCard(b, CardType.Skill, 0);
            Expect(energy, "BCAD");
            Expect(type, "DABC");
            Expect(null, "ABCD");
            if (!hand.ActiveHolders.SequenceEqual([a, b, c, d]))
                throw new InvalidOperationException("A holder was replaced.");

            SetCard(b, CardType.Attack, 2);
            container.RemoveChild(d);
            Expect(energy, "CAB");
            container.RemoveChild(b);
            container.AddChild(b);
            container.MoveChild(b, 1);
            Expect(energy, "CAB");
            Expect(null, "ABC");
            Expect(type, "BAC");
            container.RemoveChild(b);
            container.AddChild(b);
            Expect(type, "BAC");
            Expect(null, "ACB");
            Expect(energy, "CAB");
            container.RemoveChild(b);
            Add("F", CardType.Skill, 0);
            Expect(energy, "CFA");
            container.AddChild(b);
            Add("X", CardType.Attack, 0, true);
            Add("N", CardType.Status, -1);
            Expect(energy, "CFABXN");
            Expect(energy, "BACFXN", descending: true);
            _costReads = 0;
            Expect(energy, "BACFXN", descending: true);
            if (_costReads != 0) throw new InvalidOperationException("Direction invalidated an unchanged layout.");
            Expect(energy, "CFABXN");
            SetCard(b, CardType.Attack, 0);
            Expect(energy, "CFBAXN");
            Expect(null, "ACFBXN");
            var visibility = AccessTools.Field(typeof(NCard), "_visibility");
            visibility.SetValue(c.CardNode, ModelVisibility.NotSeen);
            Expect(energy, "FCBAXN");
            Expect(type, "BCXAFN");
            Add("G", CardType.Attack, 1);
            Expect(type, "BCXGAFN");
            visibility.SetValue(c.CardNode, ModelVisibility.Visible);
            Expect(type, "BXGAFCN");
            Expect(null, "ACFBXNG");
        }
        finally
        {
            CombatScene.Fixture.Unpatch(getCost, HarmonyPatchType.Prefix, CombatScene.Fixture.Id);
            foreach (var holder in holders)
            {
                holder.CardNode!.Free();
                holder.Free();
            }
            hand.Free();
        }
    }
}
