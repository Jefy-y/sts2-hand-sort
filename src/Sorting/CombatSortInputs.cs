using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace HandSort;

// Powers and relics can change costs or keywords before the next combat notification.
// Check shared sources once per hand instead of running every modifier on every hover.
internal sealed class CombatSortInputs
{
    private readonly record struct Relic(RelicModel Model, RelicStatus Status, int Stacks, bool Melted)
    {
        internal Relic(RelicModel model) : this(model, model.Status, model.StackCount, model.IsMelted) { }
    }

    private readonly List<Relic> _relics = [];
    private readonly List<(PowerModel Model, int Amount, bool FreePlay)> _powers = [];
    private IReadOnlyList<Creature> _allies = [];
    private CardModel? _costCard;

    // Void Form's remaining free plays change independently of its stack count.
    // All cards in the local hand share that allowance, so one visible card suffices.
    private (PowerModel, int, bool) ReadPower(PowerModel power) =>
        (power, power.Amount, power is VoidFormPower form && _costCard != null &&
            !HandHooks.VoidFormSkips(form, _costCard));

    internal void Capture(CardModel? handCard, bool hasEnergy = false)
    {
        _costCard = hasEnergy ? handCard : null;
        _relics.Clear();
        _powers.Clear();
        // Ensemble on a teammate can make the entire local hand free.
        _allies = handCard?.Owner?.Creature.CombatState?.Allies ?? [];
        foreach (var ally in _allies)
        {
            if (ally.Player is { } player)
                foreach (var relic in player.Relics) _relics.Add(new(relic));
            foreach (var power in ally.Powers) _powers.Add(ReadPower(power));
        }
    }

    internal bool IsCurrent()
    {
        int r = 0, p = 0;
        for (int i = 0; i < _allies.Count; i++)
        {
            var ally = _allies[i];
            if (ally.Player is { Relics: var relics })
            {
                for (int j = 0; j < relics.Count; j++)
                    if (r == _relics.Count || _relics[r++] != new Relic(relics[j])) return false;
            }

            var powers = ally.Powers;
            for (int j = 0; j < powers.Count; j++)
                if (p == _powers.Count || _powers[p++] != ReadPower(powers[j])) return false;
        }
        return r == _relics.Count && p == _powers.Count;
    }
}
