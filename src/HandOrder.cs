namespace HandSort;

internal enum SortRule { Type, Energy }

internal sealed class HandOrder<T>(IEqualityComparer<T>? comparer = null) where T : notnull
{
    private readonly IEqualityComparer<T> _identity = comparer ?? EqualityComparer<T>.Default;
    private readonly List<T> _original = [];

    internal T[] Arrange(IReadOnlyList<T> children, Func<T, (int Primary, int Secondary)>? key,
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

        // OrderBy is stable, so cards with the same type and cost retain original hand order.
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
    internal static (int Primary, int Secondary) For(SortRule rule, string type, int amount, bool costsX = false)
    {
        int group = Type(type);
        int cost = Energy(amount, costsX);
        return rule == SortRule.Type ? (group, cost) : (cost, group);
    }

    private static int Type(string type) => type switch
    {
        "Attack" => 0,
        "Skill" => 1,
        "Power" => 2,
        "Status" => 3,
        "Curse" => 4,
        "Quest" => 5,
        _ => 6
    };

    // Shift numeric keys down by two to leave room above every cost for X and missing.
    private static int Energy(int amount, bool costsX) =>
        costsX ? int.MaxValue - 1 : amount < 0 ? int.MaxValue : amount - 2;
}
