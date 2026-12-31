using System.Runtime.Loader;
using System.Text.Json;
using Godot;
using HandSort;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

internal static class Probe
{
    // Godot calls this in a temporary game directory with its own settings.
    internal static async void Run()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        try
        {
            string root = Path.GetDirectoryName(OS.GetExecutablePath())!;
            var home = System.Environment.GetEnvironmentVariable("HOME");
            string userDir = Path.GetFullPath(ProjectSettings.GlobalizePath("user://"));
            if (string.IsNullOrEmpty(home) || !userDir.StartsWith(home + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException($"The game’s user directory is not isolated. {userDir} vs {home}");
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

            await CheckLoadedMod(tree);
            GD.Print($"MOD CHECK PASS  HandSort {gameVersion} loader, ordering, input and combat HUD.");
            tree.Quit();
        }
        catch (Exception e)
        {
            GD.PrintErr(e);
            tree.Quit(1);
        }
    }

    // Keep types that reference HandSort out of the loader until the game resolves its assembly.
    private static async Task CheckLoadedMod(SceneTree tree)
    {
        if (System.Environment.GetEnvironmentVariable("HAND_SORT_RESTART") != "1")
            CheckSettings();
        HandChecks.Run(tree);
        ControlChecks.Run();
        foreach (var (type, name) in new[]
        {
            (typeof(NCombatUi), "Activate"), (typeof(NCombatUi), "Deactivate"), (typeof(NCombatUi), "OnCombatEnded"),
            (typeof(NPlayerHand), "RefreshLayout"), (typeof(NPlayerHand), "OnCombatStateChanged"),
            (typeof(NPlayerHand), "StartCardPlay"), (typeof(NPlayerHand), "OnHolderFocused"),
            (typeof(CardPileCmd), "DrawInternal"), (typeof(CardPileCmd), nameof(CardPileCmd.Shuffle)),
            (typeof(CardModel), nameof(CardModel.AddKeyword)), (typeof(CardModel), nameof(CardModel.RemoveKeyword)),
            (typeof(NCardPlay), "TryPlayCard"), (typeof(NCardPlay), "Cleanup"),
            (typeof(NPlayerHand), "GetHandInsertIndex"),
            (typeof(NCard), "UpdateEnergyCostVisuals"), (typeof(NCard), nameof(NCard.PlayRandomizeCostAnim)),
            (typeof(NHandCardHolder), "SetDefaultTargets"), (typeof(NHandCardHolder), "OnModelChanged")
        })
        {
            var method = AccessTools.Method(type, name);
            if (method == null || Harmony.GetPatchInfo(method)?.Owners.Contains("HandSort") != true)
                throw new InvalidOperationException($"Missing HandSort patch on {type.Name}.{name}");
        }

        await CombatChecks.Run(tree);
    }

    private static void CheckSettings()
    {
        const string path = "user://HandSort.cfg";
        if (Godot.FileAccess.FileExists(path))
            throw new InvalidOperationException("Expected a fresh settings directory for the first run.");
        var fresh = SortPreferences.Load();
        if (fresh != new SortPreferences(false, SortRule.Type) ||
            !fresh.Groups.SequenceEqual([KeywordGroup.Other, KeywordGroup.Unplayable]))
            throw new InvalidOperationException("Unexpected sort settings or keyword order on first launch.");

        using var config = new ConfigFile();
        SortPreferences Read()
        {
            if (config.Save(path) != Error.Ok) throw new InvalidOperationException("Could not write the test settings.");
            return SortPreferences.Load();
        }

        void RoundTrip(SortPreferences preferences)
        {
            preferences.Save();
            if (SortPreferences.Load() != preferences)
                throw new InvalidOperationException("Saving and reloading changed the sort settings.");
        }

        // 0.1.x shipped Type and Energy. No other setting should introduce a rule.
        config.SetValue("sort", "enabled", true);
        config.SetValue("sort", "rule", "Type");
        if (Read() != new SortPreferences(true, SortRule.Type))
            throw new InvalidOperationException("The published Type preference was lost.");
        config.SetValue("sort", "rule", "Energy");
        var energy = Read();
        if (energy != new SortPreferences(true, SortRule.Energy))
            throw new InvalidOperationException("The published Energy preference was lost.");
        config.SetValue("sort", "descending", true);
        config.SetValue("keywords", "Innate", "First");
        if (Read() != energy)
            throw new InvalidOperationException("Retired preview options added a rule or changed its direction.");

        // An explicitly saved order is a player choice, even if it matched the old defaults.
        string[] previousOrder = ["Unplayable", "Ethereal", "Innate", "Retain", "Sly", "Exhaust", "Eternal", "Other"];
        config.SetValue("sort", "rules", new[] { "Keywords" });
        config.SetValue("sort", "groups", previousOrder);
        var previous = Read();
        if (!previous.Enabled || !previous.Rules.SequenceEqual([SortRule.Keywords]) ||
            !previous.Groups.Select(group => group.ToString()).SequenceEqual(previousOrder))
            throw new InvalidOperationException("The previous full keyword order was replaced.");
        RoundTrip(previous);
        config.SetValue("sort", "groups", new[] { "Other" });
        var otherOnly = Read();
        if (!otherOnly.Groups.SequenceEqual([KeywordGroup.Other]))
            throw new InvalidOperationException("A removed keyword was re-enabled.");
        RoundTrip(otherOnly);

        config.SetValue("sort", "rules", new[] { "Type", "Keywords", "Rarity" });
        config.SetValue("sort", "groups", new[] { "Innate", "Retain", "Ethereal", "Other", "Unplayable" });
        config.SetValue("sort", "descending_rules", new[] { "Rarity" });
        config.SetValue("sort", "block_while_sorting", true);
        var saved = Read();
        if (!saved.Enabled || !saved.BlockWhileSorting ||
            !saved.Rules.SequenceEqual([SortRule.Type, SortRule.Keywords, SortRule.Rarity]) ||
            !saved.Groups.SequenceEqual([KeywordGroup.Innate, KeywordGroup.Retain, KeywordGroup.Ethereal,
                KeywordGroup.Other, KeywordGroup.Unplayable]) ||
            !saved.IsDescending(SortRule.Rarity) || saved.IsDescending(SortRule.Type))
            throw new InvalidOperationException("The ordered rules, groups or directions did not take precedence.");
        RoundTrip(saved);
        var edited = saved.Add(SortRule.Energy).Flip(SortRule.Energy).Move(KeywordGroup.Other, 0)
            .Remove(KeywordGroup.Innate).Add(KeywordGroup.Exhaust);
        RoundTrip(edited with { Enabled = false });
        var removed = edited.Remove(SortRule.Keywords).Remove(SortRule.Energy);
        RoundTrip(removed);
        if (!SortPreferences.Load().Add(SortRule.Energy).IsDescending(SortRule.Energy))
            throw new InvalidOperationException("A removed rule forgot its saved direction.");
        config.Clear();
        config.Load(path);
        if (config.HasSection("keywords") || config.HasSectionKey("sort", "rule") || config.HasSectionKey("sort", "descending"))
            throw new InvalidOperationException("Obsolete pin or single-rule overrides were still written.");

        config.SetValue("sort", "rules", new[] { "Keywords", "bad", "2", "Energy", "Keywords", "Type, Rarity" });
        config.SetValue("sort", "groups", new[] { "Innate", "Innate", "bad", "Retain", "3" });
        config.SetValue("sort", "descending_rules", new[] { "Energy", "Unknown", "Keywords", "Energy" });
        var repaired = Read();
        if (!repaired.Rules.SequenceEqual([SortRule.Keywords, SortRule.Energy]) ||
            !repaired.Groups.SequenceEqual([KeywordGroup.Innate, KeywordGroup.Retain, KeywordGroup.Other]) ||
            !repaired.IsDescending(SortRule.Energy) || repaired.IsDescending(SortRule.Keywords))
            throw new InvalidOperationException("Malformed rows displaced valid rows or removed Other cards.");
        RoundTrip(repaired);
        config.SetValue("sort", "rules", new[] { "Unknown", "0" });
        config.SetValue("sort", "groups", 123);
        config.SetValue("sort", "descending_rules", false);
        config.SetValue("sort", "enabled", "true");
        if (Read() != new SortPreferences { BlockWhileSorting = true })
            throw new InvalidOperationException("Invalid rows and flag types did not fall back to valid settings.");
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
    }
}
