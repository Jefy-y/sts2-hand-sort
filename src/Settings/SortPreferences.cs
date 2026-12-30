using System.Collections.Immutable;

namespace HandSort;

internal enum KeywordGroup { Other, Unplayable, Ethereal, Innate, Retain, Sly, Exhaust, Eternal }

internal readonly partial record struct SortPreferences
{
    private static readonly ImmutableList<SortRule> DefaultRules = [SortRule.Type];
    private static readonly ImmutableList<KeywordGroup> DefaultGroups =
    [
        KeywordGroup.Unplayable, KeywordGroup.Ethereal, KeywordGroup.Innate, KeywordGroup.Retain,
        KeywordGroup.Sly, KeywordGroup.Exhaust, KeywordGroup.Eternal, KeywordGroup.Other
    ];

    internal SortPreferences(bool enabled, params SortRule[] rules)
    {
        Enabled = enabled;
        var order = rules.Where(Enum.IsDefined).Distinct().ToImmutableList();
        if (order.Count > 0) RuleOrder = order;
    }

    internal bool Enabled { get; init; }
    internal bool BlockWhileSorting { get; init; }
    private ImmutableList<SortRule>? RuleOrder { get; init; }
    private ImmutableList<KeywordGroup>? GroupOrder { get; init; }
    private int Directions { get; init; }

    internal ImmutableList<SortRule> Rules => RuleOrder ?? DefaultRules;
    internal ImmutableList<KeywordGroup> Groups => GroupOrder ?? DefaultGroups;
    internal bool HasEnergy => Rules.Contains(SortRule.Energy);
    internal bool HasKeywords => Rules.Contains(SortRule.Keywords);

    // Keep the direction even when a rule is temporarily removed.
    private static int DirectionFlag(SortRule rule) =>
        rule is SortRule.Type or SortRule.Energy or SortRule.Rarity ? 1 << (int)rule : 0;

    internal bool IsDescending(SortRule rule) => (Directions & DirectionFlag(rule)) != 0;
    internal SortPreferences Flip(SortRule rule) =>
        Rules.Contains(rule) ? this with { Directions = Directions ^ DirectionFlag(rule) } : this;

    internal SortPreferences Add(SortRule rule) =>
        Enum.IsDefined(rule) && !Rules.Contains(rule) ? this with { RuleOrder = Rules.Add(rule) } : this;

    internal SortPreferences Remove(SortRule rule) =>
        Rules.Count > 1 ? this with { RuleOrder = Rules.Remove(rule) } : this;

    internal SortPreferences Move(SortRule rule, int destinationIndex) =>
        this with { RuleOrder = Move(Rules, rule, destinationIndex) };

    internal SortPreferences Add(KeywordGroup group) => Enum.IsDefined(group) && !Groups.Contains(group)
        ? this with { GroupOrder = Groups.Insert(Groups.IndexOf(KeywordGroup.Other), group) } : this;

    internal SortPreferences Remove(KeywordGroup group) =>
        group == KeywordGroup.Other ? this : this with { GroupOrder = Groups.Remove(group) };

    internal SortPreferences Move(KeywordGroup group, int destinationIndex) =>
        this with { GroupOrder = Move(Groups, group, destinationIndex) };

    private static ImmutableList<T> Move<T>(ImmutableList<T> rows, T row, int destination)
    {
        int index = rows.IndexOf(row);
        if (index < 0 || index == destination || destination < 0 || destination >= rows.Count) return rows;
        return rows.RemoveAt(index).Insert(destination, row);
    }

    // Other's position controls display order only. Named matches always take precedence.
    internal KeywordGroup FirstMatch(Func<KeywordGroup, bool> matches)
    {
        foreach (var group in Groups)
            if (group != KeywordGroup.Other && matches(group)) return group;
        return KeywordGroup.Other;
    }

    public bool Equals(SortPreferences other) =>
        Enabled == other.Enabled && BlockWhileSorting == other.BlockWhileSorting && Directions == other.Directions &&
        (Rules == other.Rules || Rules.SequenceEqual(other.Rules)) &&
        (Groups == other.Groups || Groups.SequenceEqual(other.Groups));

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Enabled);
        hash.Add(BlockWhileSorting);
        hash.Add(Directions);
        foreach (var rule in Rules) hash.Add(rule);
        foreach (var group in Groups) hash.Add(group);
        return hash.ToHashCode();
    }
}
