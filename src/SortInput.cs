using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace HandSort;

// Local modifiers can change silently. The public local cost clamps negatives to zero,
// losing a distinction that matters to relics such as Spiked Gauntlets.
internal readonly struct SortInput
{
    private readonly record struct Modifier(LocalCostType Type, int Amount, bool ReduceOnly)
    {
        internal Modifier(LocalCostModifier m) : this(m.Type, m.Amount, m.IsReduceOnly) { }
    }

    private readonly CardModel? _model;
    private readonly CardType _type;
    private readonly CardEnergyCost? _cost;
    private readonly CardKeyword[]? _keywords;
    private readonly AfflictionModel? _affliction;
    private readonly int _base;
    private readonly Modifier[]? _modifiers;

    internal SortInput(CardModel? model, SortRule rule)
    {
        _model = model;
        if (model == null) return;
        _type = model.Type;
        _cost = model.EnergyCost;
        int amount = _cost.CostsX ? 0 : _cost.GetWithModifiers(CostModifiers.All);
        Key = SortKeys.For(rule, _type.ToString(), amount, _cost.CostsX);

        _affliction = model.Affliction;
        if (model.IsMutable) _keywords = HandHooks.LocalKeywords(model).ToArray();
        _base = HandHooks.BaseCost(_cost);
        var modifiers = HandHooks.Modifiers(_cost);
        if (modifiers.Count == 0) return;
        _modifiers = new Modifier[modifiers.Count];
        for (int i = 0; i < modifiers.Count; i++) _modifiers[i] = new(modifiers[i]);
    }

    internal bool IsSortable => _model != null;
    internal (int Primary, int Secondary) Key { get; }

    internal bool Matches(CardModel? model)
    {
        if (!ReferenceEquals(model, _model)) return false;
        if (model == null) return true;
        if (model.Type != _type || _cost == null) return false;
        if (!ReferenceEquals(_cost, model.EnergyCost) || HandHooks.BaseCost(_cost) != _base) return false;
        if (!ReferenceEquals(model.Affliction, _affliction)) return false;
        if (_keywords != null)
        {
            var current = HandHooks.LocalKeywords(model);
            if (current.Count != _keywords.Length) return false;
            foreach (var keyword in _keywords)
                if (!current.Contains(keyword)) return false;
        }

        var modifiers = HandHooks.Modifiers(_cost);
        if (_modifiers == null) return modifiers.Count == 0;
        if (modifiers.Count != _modifiers.Length) return false;
        for (int i = 0; i < modifiers.Count; i++)
            if (_modifiers[i] != new Modifier(modifiers[i])) return false;
        return true;
    }
}
