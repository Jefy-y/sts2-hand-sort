using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace HandSort;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public const string Id = "HandSort";

    public static void Initialize()
    {
        var harmony = new Harmony(Id);
        try
        {
            // Resolve the private game members before installing any controls.
            _ = HandHooks.CanPlay;
            _ = HandHooks.CostTween;
            _ = HandHooks.Layout;
            _ = HandHooks.Awaiting;
            _ = HandHooks.BaseCost;
            _ = HandHooks.Modifiers;
            _ = HandHooks.LocalKeywords;
            _ = HandHooks.VoidFormSkips;
            harmony.PatchAll(typeof(ModEntry).Assembly);
            GD.Print($"[{Id}] {ModText.Current.Loaded}");
        }
        catch (Exception e)
        {
            harmony.UnpatchAll(Id);
            GD.PushWarning($"[{Id}] Hand sorting disabled. {e}");
        }
    }
}
