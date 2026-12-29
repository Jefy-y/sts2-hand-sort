using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HandSort;

// Layout skips non-card children, but the game's drag and focus code uses raw node indices.
// Translate at those two call sites only. Changing Node.GetIndex globally would affect every UI.
[HarmonyPatch(typeof(NPlayerHand))]
internal static class HandSlotPatches
{
    [HarmonyTranspiler, HarmonyPatch("StartCardPlay")]
    private static IEnumerable<CodeInstruction> DragSlot(IEnumerable<CodeInstruction> instructions) =>
        UseCardSlots(instructions);

    [HarmonyTranspiler, HarmonyPatch("OnHolderFocused")]
    private static IEnumerable<CodeInstruction> FocusSlot(IEnumerable<CodeInstruction> instructions) =>
        UseCardSlots(instructions);

    private static IEnumerable<CodeInstruction> UseCardSlots(IEnumerable<CodeInstruction> instructions) =>
        Transpilers.MethodReplacer(instructions,
            AccessTools.Method(typeof(Node), nameof(Node.GetIndex), [typeof(bool)]),
            AccessTools.Method(typeof(HandSlotPatches), nameof(CardSlot)));

    private static int CardSlot(Node node, bool includeInternal)
    {
        int index = node.GetIndex(includeInternal);
        if (includeInternal || node is not NHandCardHolder || node.GetParent() is not Control container ||
            container != NPlayerHand.Instance?.CardHolderContainer) return index;

        int slot = index;
        for (int i = 0; i < index; i++)
            if (container.GetChild(i) is not NHandCardHolder holder || !holder.IsVisibleInTree()) slot--;
        return slot;
    }

    // Reinsertion uses the complete hand, including cards hidden by the selection filter.
    [HarmonyPostfix, HarmonyPatch("GetHandInsertIndex")]
    private static void InsertIndex(NPlayerHand __instance, ref int __result)
    {
        if (__result < 0 || __instance != NPlayerHand.Instance) return;
        var container = __instance.CardHolderContainer;
        int count = container.GetChildCount();
        for (int i = 0; i < count && i <= __result; i++)
            if (container.GetChild(i) is not NHandCardHolder) __result++;
    }
}
