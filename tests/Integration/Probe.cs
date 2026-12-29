using System.Text.Json;
using System.Runtime.Loader;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;

internal static class Probe
{
    // Godot calls this in a temporary game directory with its own settings.
    internal static async void Run()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        try
        {
            string root = Path.GetDirectoryName(OS.GetExecutablePath())!;
            using var info = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "release_info.json")));
            var gameVersion = SemanticVersion.FromString(info.RootElement.GetProperty("version").GetString()!);
            var settings = new ModSettings
            {
                PlayerAgreedToModLoading = true,
                ModList = [new SettingsSaveMod { Id = "HandSort", Source = ModSource.ModsDirectory, IsEnabled = true }]
            };
            await ModManager.Initialize(new ModManagerFileIo(), settings, gameVersion);
            var mod = ModManager.Mods.SingleOrDefault(m => m.manifest?.id == "HandSort")
                ?? throw new InvalidOperationException("The game did not find HandSort.");
            // An initializer can throw even when the loader marks the DLL as loaded.
            if (mod.state != ModLoadState.Loaded || mod.errors is { Count: > 0 })
            {
                var errors = mod.errors?.Select(e => e.LocEntryKey) ?? [];
                throw new InvalidOperationException($"HandSort failed its load check ({mod.state}). {string.Join(", ", errors)}");
            }

            if (mod.assemblies?.Any(a => a.GetName().Name == "HandSort") != true)
                throw new InvalidOperationException("The game did not load HandSort.dll.");

            var assembly = mod.assemblies!.Single(a => a.GetName().Name == "HandSort");
            AssemblyLoadContext.Default.Resolving += (_, name) => name.Name == "HandSort" ? assembly : null;

            HandChecks.Run(tree);
            ControlChecks.Run();
            foreach (var (type, name) in new[]
            {
                (typeof(NCombatUi), "Activate"), (typeof(NCombatUi), "Deactivate"),
                (typeof(NPlayerHand), "RefreshLayout"), (typeof(NPlayerHand), "OnCombatStateChanged"),
                (typeof(NPlayerHand), "StartCardPlay"), (typeof(NPlayerHand), "OnHolderFocused"),
                (typeof(NPlayerHand), "GetHandInsertIndex"),
                (typeof(NCard), "UpdateEnergyCostVisuals"),
                (typeof(NHandCardHolder), "SetDefaultTargets"), (typeof(NHandCardHolder), "OnModelChanged")
            })
            {
                var method = AccessTools.Method(type, name);
                if (method == null || Harmony.GetPatchInfo(method)?.Owners.Contains("HandSort") != true)
                    throw new InvalidOperationException($"Missing HandSort patch on {type.Name}.{name}");
            }

            await CombatChecks.Run(tree);
            GD.Print($"MOD CHECK PASS  HandSort {gameVersion} loader, ordering, input and combat HUD.");
            tree.Quit();
        }
        catch (Exception e)
        {
            GD.PrintErr(e);
            tree.Quit(1);
        }
    }
}
