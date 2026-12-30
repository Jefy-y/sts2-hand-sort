namespace HandSort;

internal enum SortRule { Type, Energy, Rarity, Keywords }

internal sealed class HandOrder<T>(IEqualityComparer<T>? comparer = null) where T : notnull
{
    private readonly IEqualityComparer<T> _identity = comparer ?? EqualityComparer<T>.Default;
    private readonly List<T> _original = [];

    internal T[] Arrange(IReadOnlyList<T> children, Func<T, (int, int, int, int)>? key,
        Func<T, bool>? visible = null)
    {
        // Only new holders take their index from the tree. Survivors may already be sorted.
        _original.RemoveAll(item => !children.Contains(item, _identity));
        for (int index = 0; index < children.Count; index++)
        {
            T item = children[index];
            if (!_original.Contains(item, _identity))
                _original.Insert(index, item);
        }

        if (key == null)
            return _original.ToArray();

        // Always sort the original order so ties survive direction and mode changes.
        if (visible == null)
            return _original.OrderBy(key).ToArray();

        var sorted = _original.Where(visible).OrderBy(key).ToArray();
        var result = children.ToArray();
        int next = 0;
        for (int index = 0; index < result.Length; index++)
        {
            if (visible(result[index]))
                result[index] = sorted[next++];
        }
        return result;
    }

    internal void Remove(T item) => _original.RemoveAll(holder => _identity.Equals(holder, item));

    internal void Clear() => _original.Clear();
}

internal static class SortKeys
{
    private const int Unranked = int.MaxValue;
    private const int XCost = Unranked - 1;

    internal static (int, int, int, int) For(SortPreferences preferences, string? type, int amount,
        bool costsX = false, string? rarity = null, KeywordGroup group = KeywordGroup.Other)
    {
        // Tuples compare left to right. Unused fields are constant so only the selected
        // rules can break ties, and OrderBy preserves arrival order for complete ties.
        return (Rank(0), Rank(1), Rank(2), Rank(3));

        int Rank(int index)
        {
            if (index >= preferences.Rules.Count) return 0;
            var rule = preferences.Rules[index];
            int rank = rule switch
            {
                SortRule.Type => Type(type),
                SortRule.Energy => Energy(amount, costsX),
                SortRule.Rarity => Rarity(rarity),
                SortRule.Keywords => preferences.Groups.IndexOf(group),
                _ => Unranked
            };
            // Reverse only ranked values. X and unranked cards stay at the end.
            return preferences.IsDescending(rule) && rank < XCost ? -rank : rank;
        }
    }

    // The card library ranks special cards differently from their enum values.
    private static int Rarity(string? rarity) => rarity switch
    {
        "Basic" => 0,
        "Common" => 1,
        "Uncommon" => 2,
        "Rare" => 3,
        "Ancient" => 4,
        "Status" => 5,
        "Curse" => 6,
        "Event" => 7,
        "Quest" => 8,
        "Token" => 9,
        _ => Unranked
    };

    private static int Type(string? type) => type switch
    {
        "Attack" => 0,
        "Skill" => 1,
        "Power" => 2,
        "Status" => 3,
        "Curse" => 4,
        "Quest" => 5,
        _ => Unranked
    };

    // Shift numeric keys down by two to leave room above every cost for X and missing.
    private static int Energy(int amount, bool costsX) =>
        costsX ? XCost : amount < 0 ? Unranked : amount - 2;
}
