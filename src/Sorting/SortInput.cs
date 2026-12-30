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
    private readonly CardRarity? _rarity;
    private readonly CardEnergyCost? _cost;
    private readonly CardKeyword[]? _keywords;
    private readonly (bool Retain, bool Sly)? _temporary;
    private readonly AfflictionModel? _affliction;
    private readonly int _base;
    private readonly Modifier[]? _modifiers;

    internal SortInput(CardModel? model, SortPreferences preferences)
    {
        _model = model;
        if (model == null) return;
        _type = model.Type;
        if (preferences.HasKeywords && preferences.Groups.Count > 1)
        {
            _temporary = TurnKeywords(model);
            Group = GroupFor(model, preferences, _temporary.Value);
        }
        string? type = preferences.Rules.Contains(SortRule.Type) ? _type.ToString() : null;
        if (preferences.Rules.Contains(SortRule.Rarity)) _rarity = model.Rarity;
        if (preferences.HasEnergy) _cost = model.EnergyCost;
        int amount = _cost is { CostsX: false } ? _cost.GetWithModifiers(CostModifiers.All) : 0;
        Key = SortKeys.For(preferences, type, amount, _cost?.CostsX ?? false, _rarity?.ToString(), Group);

        if (!UsesCombatModifiers) return;
        _affliction = model.Affliction;
        if (model.IsMutable) _keywords = HandHooks.LocalKeywords(model).ToArray();
        if (_cost == null) return;
        _base = HandHooks.BaseCost(_cost);
        var modifiers = HandHooks.Modifiers(_cost);
        if (modifiers.Count == 0) return;
        _modifiers = new Modifier[modifiers.Count];
        for (int i = 0; i < modifiers.Count; i++) _modifiers[i] = new(modifiers[i]);
    }

    internal bool IsSortable => _model != null;
    internal bool UsesCombatModifiers => _cost != null || _temporary.HasValue;
    internal (int, int, int, int) Key { get; }
    internal KeywordGroup Group { get; }

    internal static KeywordGroup GroupFor(CardModel model, SortPreferences preferences) =>
        GroupFor(model, preferences, TurnKeywords(model));

    private static KeywordGroup GroupFor(CardModel model, SortPreferences preferences, (bool Retain, bool Sly) turn)
    {
        var keywords = model.Keywords;
        return preferences.FirstMatch(group => group switch
        {
            KeywordGroup.Unplayable => keywords.Contains(CardKeyword.Unplayable),
            KeywordGroup.Ethereal => keywords.Contains(CardKeyword.Ethereal),
            KeywordGroup.Innate => keywords.Contains(CardKeyword.Innate),
            KeywordGroup.Retain => turn.Retain || keywords.Contains(CardKeyword.Retain),
            KeywordGroup.Sly => turn.Sly || keywords.Contains(CardKeyword.Sly),
            KeywordGroup.Exhaust => keywords.Contains(CardKeyword.Exhaust),
            KeywordGroup.Eternal => keywords.Contains(CardKeyword.Eternal),
            _ => false
        });
    }

    // Expiring these two flags does not fire KeywordsChanged. Checking them directly
    // avoids running all combat keyword modifiers again on every hover.
    private static (bool Retain, bool Sly) TurnKeywords(CardModel card) =>
        (HandHooks.TurnRetain(card), HandHooks.TurnSly(card));

    internal bool Matches(CardModel? model)
    {
        if (!ReferenceEquals(model, _model)) return false;
        if (model == null) return true;
        if (model.Type != _type) return false;
        if (_rarity.HasValue && model.Rarity != _rarity.Value) return false;
        if (!UsesCombatModifiers) return true;
        if (!ReferenceEquals(model.Affliction, _affliction)) return false;
        if (_temporary is { } previous && previous != TurnKeywords(model)) return false;
        if (_keywords != null)
        {
            var current = HandHooks.LocalKeywords(model);
            if (current.Count != _keywords.Length) return false;
            foreach (var keyword in _keywords)
                if (!current.Contains(keyword)) return false;
        }

        if (_cost == null) return true;
        if (!ReferenceEquals(_cost, model.EnergyCost) || HandHooks.BaseCost(_cost) != _base) return false;
        var modifiers = HandHooks.Modifiers(_cost);
        if (_modifiers == null) return modifiers.Count == 0;
        if (modifiers.Count != _modifiers.Length) return false;
        for (int i = 0; i < modifiers.Count; i++)
            if (_modifiers[i] != new Modifier(modifiers[i])) return false;
        return true;
    }
}
