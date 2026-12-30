using Godot;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HandSort;

// Only the display nodes move. The game continues to own the pile and the layout animation.
internal sealed class HandView : IDisposable
{
    private static readonly float TwoCardSpacing =
        MathF.Abs(HandPosHelper.GetPosition(2, 1).X - HandPosHelper.GetPosition(2, 0).X);

    private readonly NPlayerHand _hand;
    private readonly Control _container;
    private readonly HandOrder<NHandCardHolder> _order = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<NHandCardHolder, SortInput> _inputs = new(ReferenceEqualityComparer.Instance);
    private readonly List<NHandCardHolder> _slots = [];
    private readonly CombatSortInputs _combatInputs = new();
    private SortPreferences _active;
    private (ulong Id, int Index, int Slot) _dragOrigin;
    private bool _dirty = true;

    internal HandView(NPlayerHand hand)
    {
        _hand = hand;
        _container = hand.CardHolderContainer;
        _container.ChildExitingTree += OnExit;
        _container.ChildOrderChanged += Invalidate;
    }

    // A drag can return the same holder before the next layout. Its new index then matters.
    private void OnExit(Node node)
    {
        if (node is not NHandCardHolder holder) return;
        if (_hand.IsAwaitingPlay(holder))
        {
            // The game reserves the shortcut for a held card until it is played or returned.
            int slot = _slots.IndexOf(holder);
            _dragOrigin = (holder.GetInstanceId(), holder.GetIndex(), slot);
            if (slot >= 0) _slots.RemoveAt(slot);
        }
        if (!_active.Enabled) return;
        _order.Remove(holder);
        _inputs.Remove(holder);
    }

    internal void RestoreDragSlots(NHandCardHolder holder)
    {
        if (_dragOrigin.Id != holder.GetInstanceId()) return;
        var (_, index, slot) = _dragOrigin;
        _dragOrigin = default;
        if (slot >= 0 && slot <= _slots.Count) _slots.Insert(slot, holder);
        int count = _container.GetChildCount();
        if (index >= count || holder.GetIndex() == index) return;

        // Removing a card can shift a control that was to its right. Reopen the old
        // physical slot, then put the cards in the order the game just assigned.
        var order = _container.GetChildren().OfType<NHandCardHolder>().ToArray();
        if (order.Length == count) return;
        _container.MoveChild(holder, index);
        PlaceCards(_container.GetChildren(), order);
    }

    internal void Invalidate() => _dirty = true;

    // Sorting off and a rolling cost both leave a visible card without a sort key.
    internal KeywordGroup? GroupFor(NHandCardHolder holder) =>
        _inputs.TryGetValue(holder, out var input) && input.IsSortable ? input.Group : null;

    internal void ReturnHeldCard()
    {
        // Cancel the current drag only. CancelAllCardPlay also returns queued holders.
        if (!_hand.InCardPlay) return;
        var play = HandHooks.CurrentPlay(_hand);
        if (!play.IsQueuedForDeletion() && _hand.IsAwaitingPlay(play.Holder))
            play.CancelPlayCard();
    }

    internal bool SlotsSettled()
    {
        // Check adjacent slots in display order. Within a quarter of the spacing, the two
        // centers are at least half a slot apart. Ignore vertical hover and the easing tail.
        float? previousTarget = null;
        float previousDistance = 0;
        int visible = 0;
        for (int i = 0, count = _container.GetChildCount(); i < count; i++)
        {
            if (_container.GetChild(i) is not NHandCardHolder { Visible: true } holder ||
                holder.CardNode is not { Visibility: ModelVisibility.Visible }) continue;
            float target = holder.TargetPosition.X;
            float distance = MathF.Abs(holder.Position.X - target);
            if (previousTarget is float left && MathF.Max(previousDistance, distance) > MathF.Abs(target - left) / 4)
                return false;
            previousTarget = target;
            previousDistance = distance;
            visible++;
        }
        // With only one survivor there is no adjacent slot to measure.
        return visible != 1 || previousDistance <= TwoCardSpacing / 4;
    }

    internal bool IsRollingHandCost(NHandCardHolder holder) =>
        _active.HasEnergy && IsRolling(holder) &&
        (holder.GetParent() == _container || (_hand.InCardPlay && HandHooks.CurrentPlay(_hand).Holder == holder));

    private static bool IsRolling(NHandCardHolder holder) =>
        holder.Visible && holder.CardNode is { Visibility: ModelVisibility.Visible } node && CostRolling(node);

    internal bool WaitingForCost()
    {
        if (!_active.HasEnergy) return false;
        foreach (var holder in _inputs.Keys)
            if (IsRolling(holder)) return true;
        return false;
    }

    // Hover and focus run RefreshLayout too. Reuse the order until a shared or local input changes.
    private bool IsCurrent()
    {
        if (_dirty || !_combatInputs.IsCurrent()) return false;
        bool hasEnergy = _active.HasEnergy;
        foreach (var (holder, previous) in _inputs)
            if (!previous.Matches(SortableModel(holder, hasEnergy))) return false;
        return true;
    }

    internal (bool Moved, bool SlotsChanged) Arrange(SortPreferences preferences)
    {
        if (!preferences.Enabled && !_active.Enabled) return default;
        if (_active == preferences && IsCurrent()) return default;

        var children = _container.GetChildren();
        var holders = children.OfType<NHandCardHolder>().ToArray();
        CaptureInputs(holders, preferences);

        _active = preferences;
        var targets = _order.Arrange(holders, preferences.Enabled ? holder => _inputs[holder].Key : null,
            holder => _inputs[holder].IsSortable);
        if (!preferences.Enabled) _order.Clear();
        bool moved = PlaceCards(children, targets);
        bool slotsChanged = UpdateSlots(targets);
        _dirty = false;
        return (moved, slotsChanged);
    }

    // Even changing only the rightmost card moves the rest of the fan.
    private bool UpdateSlots(NHandCardHolder[] targets)
    {
        if (!_active.Enabled || !_active.BlockWhileSorting)
        {
            _slots.Clear();
            return false;
        }

        int previousCount = _slots.Count;
        bool changed = false;
        int slot = 0;
        foreach (var holder in targets)
        {
            if (!holder.Visible || holder.CardNode is not { Visibility: ModelVisibility.Visible }) continue;
            if (slot == _slots.Count) _slots.Add(holder);
            else if (_slots[slot] != holder)
            {
                _slots[slot] = holder;
                changed = true;
            }
            slot++;
        }
        _slots.RemoveRange(slot, _slots.Count - slot);
        return changed || previousCount != slot;
    }

    private void CaptureInputs(NHandCardHolder[] holders, SortPreferences preferences)
    {
        _inputs.Clear();
        CardModel? handCard = null;
        if (preferences.Enabled)
        {
            bool hasEnergy = preferences.HasEnergy;
            foreach (var holder in holders)
            {
                var model = SortableModel(holder, hasEnergy);
                var input = new SortInput(model, preferences);
                _inputs.Add(holder, input);
                if (input.UsesCombatModifiers && model is { IsMutable: true }) handCard ??= model;
            }
        }
        _combatInputs.Capture(handCard, preferences.HasEnergy);
    }

    private static CardModel? SortableModel(NHandCardHolder holder, bool hasEnergy)
    {
        if (!holder.Visible || holder.CardNode is not { Visibility: ModelVisibility.Visible } node) return null;
        return hasEnergy && CostRolling(node) ? null : node.Model;
    }

    // The model knows the cost while its label is still rolling.
    private static bool CostRolling(NCard node)
    {
        var tween = HandHooks.CostTween(node);
        return GodotObject.IsInstanceValid(tween) && tween!.IsRunning();
    }

    private bool PlaceCards(Godot.Collections.Array<Node> children, NHandCardHolder[] targets)
    {
        bool mixed = children.Count != targets.Length;
        bool moved = false;
        int next = 0;
        for (int slot = 0; slot < children.Count; slot++)
        {
            if (mixed && children[slot] is not NHandCardHolder) continue;

            var target = targets[next++];
            int from = target.GetIndex();
            if (from == slot) continue;

            // With other mods' controls between cards, swap the two holders so the
            // intervening nodes keep their slots. Never move another mod's node directly.
            var displaced = mixed && from > slot + 1 ? _container.GetChild(slot) : null;
            _container.MoveChild(target, slot);
            if (displaced != null) _container.MoveChild(displaced, from);
            moved = true;
        }
        return moved;
    }

    public void Dispose()
    {
        if (GodotObject.IsInstanceValid(_container))
        {
            _container.ChildOrderChanged -= Invalidate;
            _container.ChildExitingTree -= OnExit;
        }
        _order.Clear();
        _inputs.Clear();
        _slots.Clear();
        _combatInputs.Capture(null);
    }
}
