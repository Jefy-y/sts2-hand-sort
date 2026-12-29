using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HandSort;

[HarmonyPatch]
internal static class HandPatches
{
    private static HandSession? _session;

    [HarmonyPostfix, HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi.Activate))]
    private static void Activate(NCombatUi __instance)
    {
        if (_session?.Ui == __instance) return;
        OnExit();
        _session = new HandSession(__instance);
        __instance.TreeExiting += OnExit;
        _session.Refresh();
    }

    [HarmonyPrefix, HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi.Deactivate))]
    private static void Deactivate(NCombatUi __instance)
    {
        if (_session?.Ui == __instance) OnExit();
    }

    // Winning animates the HUD out without calling Deactivate.
    [HarmonyPrefix, HarmonyPatch(typeof(NCombatUi), "OnCombatEnded")]
    private static void EndCombat(NCombatUi __instance) => Deactivate(__instance);

    private static void OnExit()
    {
        if (_session == null) return;
        _session.Ui.TreeExiting -= OnExit;
        _session.Dispose();
        _session = null;
    }

    // The native fan, number keys and controller neighbors all consume the same child order.
    [HarmonyPrefix, HarmonyPatch(typeof(NPlayerHand), "RefreshLayout")]
    private static void BeforeLayout(NPlayerHand __instance)
    {
        if (_session?.Ui.Hand == __instance) _session.BeforeLayout();
    }

    // Returning a drag sets its first animation target before the next full layout.
    [HarmonyPrefix, HarmonyPatch(typeof(NHandCardHolder), nameof(NHandCardHolder.SetDefaultTargets))]
    private static void BeforeReturn(NHandCardHolder __instance)
    {
        if (_session != null && __instance.GetParent() == _session.Ui.Hand.CardHolderContainer)
            _session.BeforeReturn(__instance);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NPlayerHand), "OnCombatStateChanged")]
    private static void AfterState(NPlayerHand __instance)
    {
        if (_session?.Ui.Hand == __instance) _session.RequestRefresh();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NHandCardHolder), "OnModelChanged")]
    private static void AfterReplacement(NHandCardHolder __instance)
    {
        // Selection can move a card to a new holder while the freed one still receives ModelChanged.
        if (_session != null && GodotObject.IsInstanceValid(__instance) &&
            __instance.GetParent() == _session.Ui.Hand.CardHolderContainer)
            _session.RequestRefresh();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NCard), "UpdateEnergyCostVisuals")]
    private static void AfterCost(NCard __instance)
    {
        if (_session != null && __instance.GetParent() is NHandCardHolder holder &&
            holder.GetParent() == _session.Ui.Hand.CardHolderContainer)
            _session.RequestRefresh();
    }
}

internal static class HandHooks
{
    // The game's gate also checks which players participate in an extra turn.
    internal static readonly Func<NPlayerHand, bool> CanPlay =
        AccessTools.MethodDelegate<Func<NPlayerHand, bool>>(AccessTools.DeclaredMethod(typeof(NPlayerHand), "CanPlayCards"));
    internal static readonly Func<NCard, Tween?> CostTween =
        AccessTools.MethodDelegate<Func<NCard, Tween?>>(AccessTools.PropertyGetter(typeof(NCard), "RandomizeCostTween"));
    internal static readonly Action<NPlayerHand> Layout =
        AccessTools.MethodDelegate<Action<NPlayerHand>>(AccessTools.DeclaredMethod(typeof(NPlayerHand), "RefreshLayout"));
    internal static readonly AccessTools.FieldRef<NPlayerHand, HashSet<NHandCardHolder>> Awaiting =
        AccessTools.FieldRefAccess<NPlayerHand, HashSet<NHandCardHolder>>("_holdersAwaitingQueue");
    internal static readonly AccessTools.FieldRef<CardEnergyCost, int> BaseCost =
        AccessTools.FieldRefAccess<CardEnergyCost, int>("_base");
    internal static readonly AccessTools.FieldRef<CardEnergyCost, List<LocalCostModifier>> Modifiers =
        AccessTools.FieldRefAccess<CardEnergyCost, List<LocalCostModifier>>("_localModifiers");
    internal static readonly Func<CardModel, HashSet<CardKeyword>> LocalKeywords =
        AccessTools.MethodDelegate<Func<CardModel, HashSet<CardKeyword>>>(AccessTools.PropertyGetter(typeof(CardModel), "LocalKeywords"));
    internal static readonly Func<VoidFormPower, CardModel, bool> VoidFormSkips =
        AccessTools.MethodDelegate<Func<VoidFormPower, CardModel, bool>>(
            AccessTools.DeclaredMethod(typeof(VoidFormPower), "ShouldSkip", [typeof(CardModel)]));
}
