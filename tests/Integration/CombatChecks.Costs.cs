using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;

internal sealed partial class CombatChecks
{
    private void CheckSilentCostChange()
    {
        // A mod can change a local modifier without raising EnergyCostChanged.
        _hand.ForceRefreshCardIndices();
        _bash.EnergyCost.SetThisTurn(0);
        RefreshAndExpect(_bash, _inflame, _defend);
        _bash.EnergyCost.SetThisTurn(2);
        RefreshAndExpect(_inflame, _defend, _bash);

        // Only the two Basic cards can trade places when Energy breaks Rarity ties.
        Configure("AddRarity", "Rarity/Handle", "Energy/Handle");
        Expect(_defend, _bash, _inflame);
        _bash.EnergyCost.SetThisTurn(0);
        RefreshAndExpect(_bash, _defend, _inflame);
        _bash.EnergyCost.SetThisTurn(2);
        RefreshAndExpect(_defend, _bash, _inflame);
        Configure("Rarity/Remove");
        Expect(_inflame, _defend, _bash);
    }

    private void CheckPowerSurcharge()
    {
        var gauntlets = ModelDb.Relic<SpikedGauntlets>().ToMutable();
        _player.AddRelicInternal(gauntlets, silent: true);
        Check(_inflame.EnergyCost.GetWithModifiers(CostModifiers.All) == 1, "missing Power surcharge");
        RefreshAndExpect(_defend, _inflame, _bash);
        // Local costs of zero and minus one both display as zero before the relic.
        // Only zero receives the surcharge.
        _inflame.EnergyCost.AddThisTurn(-1);
        Check(_inflame.EnergyCost.GetWithModifiers(CostModifiers.All) == 0, "surcharge applied to negative cost");
        RefreshAndExpect(_inflame, _defend, _bash);
        _inflame.EnergyCost.AddThisTurn(1);
        RefreshAndExpect(_defend, _inflame, _bash);
        _player.RemoveRelicInternal(gauntlets, silent: true);
        RefreshAndExpect(_inflame, _defend, _bash);
    }

    private void CheckFreeAttack()
    {
        var power = ModelDb.Power<FreeAttackPower>().ToMutable();
        power.ApplyInternal(_player.Creature, 1, false);
        RefreshAndExpect(_bash, _inflame, _defend);
        power.RemoveInternal();
        RefreshAndExpect(_inflame, _defend, _bash);
    }

    private void CheckKeywordCost()
    {
        var power = ModelDb.Power<VeilpiercerPower>().ToMutable();
        power.ApplyInternal(_player.Creature, 1, false);
        RefreshAndExpect(_inflame, _defend, _bash);
        _bash.AddKeyword(CardKeyword.Ethereal);
        Check(_bash.EnergyCost.GetWithModifiers(CostModifiers.All) == 0, "missing Ethereal discount");
        RefreshAndExpect(_bash, _inflame, _defend);
        _bash.RemoveKeyword(CardKeyword.Ethereal);
        RefreshAndExpect(_inflame, _defend, _bash);
        power.RemoveInternal();
        _hand.ForceRefreshCardIndices();
    }

    private void CheckPeerDiscount()
    {
        var freeAttack = ModelDb.Power<FreeAttackPower>().ToMutable();
        freeAttack.ApplyInternal(_peer.Creature, 1, false);
        Check(_peerStrike.EnergyCost.GetWithModifiers(CostModifiers.All) == 0, "missing peer-only discount");
        RefreshAndExpect(_inflame, _defend, _bash);
        freeAttack.RemoveInternal();

        // Only newer builds include a power that makes teammates' cards free too.
        var model = ModelDb.All.OfType<PowerModel>().SingleOrDefault(p => p.GetType().Name == "EnsemblePower");
        if (model == null)
        {
            GD.Print("Verified peer-only discount. Ensemble is unavailable in this build.");
            return;
        }
        var ensemble = model.ToMutable();
        ensemble.ApplyInternal(_peer.Creature, 1, false);
        Check(_bash.EnergyCost.GetWithModifiers(CostModifiers.All) == 0, "missing peer discount");
        RefreshAndExpect(_defend, _bash, _inflame);
        ensemble.RemoveInternal();
        RefreshAndExpect(_inflame, _defend, _bash);
    }

    private async Task CheckVoidForm()
    {
        var power = ModelDb.Power<VoidFormPower>().ToMutable();
        power.ApplyInternal(_player.Creature, 1, false);
        RefreshAndExpect(_defend, _bash, _inflame);

        // The free play is consumed and restored without changing the power's stack count.
        await power.AfterCardPlayed(_context, SinglePlay(_strike));
        Check(_bash.EnergyCost.GetWithModifiers(CostModifiers.All) == 2, "free play was not spent");
        RefreshAndExpect(_inflame, _defend, _bash);

        await power.BeforeSideTurnStart(_context, _state.CurrentSide, _state.Allies, _state);
        Check(_bash.EnergyCost.GetWithModifiers(CostModifiers.All) == 0, "free play was not restored");
        RefreshAndExpect(_defend, _bash, _inflame);
        power.RemoveInternal();
        RefreshAndExpect(_inflame, _defend, _bash);
    }

    private CardPlay SinglePlay(CardModel card) => new()
    {
        Card = card,
        Player = _player,
        Target = null,
        ResultPile = PileType.Discard,
        Resources = new() { EnergySpent = 0, EnergyValue = 0, StarsSpent = 0, StarValue = 0 },
        IsAutoPlay = false,
        PlayIndex = 0,
        PlayCount = 1
    };

    private async Task CheckHistoryDiscount()
    {
        // The Melody mechanic and its cards are absent from 0.111.1.
        var melody = typeof(CardCmd).Assembly.GetType("MegaCrit.Sts2.Core.Commands.MelodyCmd");
        if (melody == null)
        {
            GD.Print("Skipping Melody history discount. This game build has no Melody mechanic.");
            return;
        }

        CardModel Create(string name) =>
            _state.CreateCard(ModelDb.All.OfType<CardModel>().Single(c => c.GetType().Name == name), _player);

        var limbs = Create("ChoLimbs");
        // Some builds include the model without its portrait. Keep this fixture headless.
        using var placeholder = ResourceLoader.Exists(limbs.PortraitPath) ? null : new PlaceholderTexture2D();
        placeholder?.TakeOverPath(limbs.PortraitPath);
        await Generate(limbs);
        Expect(_inflame, _defend, _bash, limbs);
        CombatManager.Instance.History.CardPlayStarted(_state, SinglePlay(Create("WahBlast")));
        RefreshAndExpect(_inflame, limbs, _defend, _bash);
        melody.GetMethod("LoseAll", [typeof(Player)])!.Invoke(null, [_player]);
        RefreshAndExpect(_inflame, _defend, _bash, limbs);
        await CardCmd.Discard(_context, limbs);
        await Frames(32);
    }

    private async Task CheckRandomizedCost()
    {
        // Confused and Snecko Oil set model costs before the labels stop rolling.
        await Frames(60);
        Configure("BlockWhileSorting");
        var held = _hand.GetCardHolder(_defend)!;
        Press(1);
        await Frames(3);
        Check(held.GetParent() == _hand, "could not pick Defend before a cost change");
        _bash.EnergyCost.SetThisTurn(0);
        _hand.GetCardHolder(_bash)!.CardNode!.PlayRandomizeCostAnim();
        Check(held.GetParent() == _hand.CardHolderContainer, "a rolling cost did not return Defend");
        Expect(_inflame, _defend, _bash);
        await Frames(2);
        CheckBlockedPick("while the sorting cost is hidden");
        await Frames(45);
        Expect(_bash, _inflame, _defend);
        _bash.EnergyCost.SetThisTurn(2);
        _bash.InvokeEnergyCostChanged();
        await Frames(5);
        Expect(_inflame, _defend, _bash);
        CheckBlockedPick("while sorting after a cost change");
        await Frames(40);
        _hand.GetCardHolder(_bash)!.CardNode!.PlayRandomizeCostAnim();
        CheckBlockedPick("at the start of a cost roll without a layout");
        await Frames(10);
        CheckBlockedPick("before the new cost is revealed");
        await Frames(40);
        await CancelShortcut(1);

        Press(1);
        await Frames(3);
        Check(held.GetParent() == _hand, "could not pick Defend before its own cost roll");
        held.CardNode!.PlayRandomizeCostAnim();
        Check(held.GetParent() == _hand.CardHolderContainer, "a card rolling its own cost stayed held");
        await Frames(45);
        await CancelShortcut(1);

        Configure("AddRarity", "Rarity/Handle", "Energy/Handle");
        await Frames(45);
        _bash.EnergyCost.SetThisTurn(0);
        _hand.GetCardHolder(_bash)!.CardNode!.PlayRandomizeCostAnim();
        await Frames(2);
        CheckBlockedPick("while a secondary Energy cost is hidden");
        Expect(_defend, _bash, _inflame);
        await Frames(45);
        Expect(_bash, _defend, _inflame);
        _bash.EnergyCost.SetThisTurn(2);
        _bash.InvokeEnergyCostChanged();
        await Frames(5);
        Expect(_defend, _bash, _inflame);
        CheckBlockedPick("while a secondary Energy change reorders tied cards");
        Configure("Rarity/Remove", "BlockWhileSorting");
        Expect(_inflame, _defend, _bash);
    }

    // Check the very first layout, before any deferred HUD update can repair a stale order.
    private void RefreshAndExpect(params CardModel[] cards)
    {
        _hand.ForceRefreshCardIndices();
        Expect(cards);
    }
}
