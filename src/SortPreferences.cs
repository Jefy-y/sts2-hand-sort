using Godot;

namespace HandSort;

// Global for this install's local user, independent of runs and save profiles.
internal readonly record struct SortPreferences(bool Enabled, SortRule Rule)
{
    private const string Path = "user://HandSort.cfg";

    internal static SortPreferences Load()
    {
        using var config = new ConfigFile();
        if (!Godot.FileAccess.FileExists(Path) || config.Load(Path) != Error.Ok)
            return new(false, SortRule.Type);

        var enabled = config.GetValue("sort", "enabled", false);
        var rule = config.GetValue("sort", "rule", nameof(SortRule.Type));
        return new(enabled.VariantType == Variant.Type.Bool && enabled.AsBool(),
            rule.AsString() == nameof(SortRule.Energy) ? SortRule.Energy : SortRule.Type);
    }

    internal void Save()
    {
        using var config = new ConfigFile();
        config.SetValue("sort", "enabled", Enabled);
        config.SetValue("sort", "rule", Rule.ToString());
        var result = config.Save(Path);
        if (result != Error.Ok)
            GD.PushWarning($"[HandSort] Could not save sort preferences ({result}). Keeping them for this session.");
    }
}
