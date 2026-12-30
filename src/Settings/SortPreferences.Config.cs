using System.Collections.Immutable;
using Godot;

namespace HandSort;

// Global for this install's local user, independent of runs and save profiles.
internal readonly partial record struct SortPreferences
{
    private const string Path = "user://HandSort.cfg";

    internal static SortPreferences Load()
    {
        using var config = new ConfigFile();
        if (!Godot.FileAccess.FileExists(Path) || config.Load(Path) != Error.Ok)
            return default;

        var rules = Rows<SortRule>("rules");
        // 0.1.x stored only Type (the default) or Energy. An explicit list always wins.
        if (!config.HasSectionKey("sort", "rules") &&
            config.GetValue("sort", "rule", "").AsString() == nameof(SortRule.Energy))
            rules = [SortRule.Energy];
        var groups = Rows<KeywordGroup>("groups").Distinct().ToImmutableList();
        if (groups.Count == 0) groups = DefaultGroups;
        if (!groups.Contains(KeywordGroup.Other)) groups = groups.Add(KeywordGroup.Other);
        int directions = 0;
        foreach (var rule in Rows<SortRule>("descending_rules")) directions |= DirectionFlag(rule);
        return new SortPreferences(Flag("enabled"), rules)
        {
            BlockWhileSorting = Flag("block_while_sorting"),
            Directions = directions,
            GroupOrder = groups
        };

        bool Flag(string key)
        {
            var value = config.GetValue("sort", key, false);
            return value.VariantType == Variant.Type.Bool && value.AsBool();
        }

        T[] Rows<T>(string key) where T : struct, Enum
        {
            var value = config.GetValue("sort", key, Array.Empty<string>());
            if (value.VariantType != Variant.Type.PackedStringArray) return [];
            return value.AsStringArray().Where(name => Enum.IsDefined(typeof(T), name))
                .Select(Enum.Parse<T>).ToArray();
        }
    }

    internal void Save()
    {
        using var config = new ConfigFile();
        config.SetValue("sort", "enabled", Enabled);
        config.SetValue("sort", "block_while_sorting", BlockWhileSorting);
        config.SetValue("sort", "rules", Rules.Select(rule => rule.ToString()).ToArray());
        config.SetValue("sort", "groups", Groups.Select(group => group.ToString()).ToArray());
        config.SetValue("sort", "descending_rules", Enum.GetValues<SortRule>().Where(IsDescending)
            .Select(rule => rule.ToString()).ToArray());
        var result = config.Save(Path);
        if (result != Error.Ok)
            GD.PushWarning($"[HandSort] Could not save sort preferences ({result}). Keeping them for this session.");
    }
}
