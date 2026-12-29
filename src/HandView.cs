using Godot;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HandSort;

// Only the display nodes move. The game continues to own the pile and the layout animation.
internal sealed class HandView : IDisposable
{
    private readonly NPlayerHand _hand;
    private readonly Control _container;
    private readonly HandOrder<NHandCardHolder> _order = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<NHandCardHolder, SortInput> _inputs = new(ReferenceEqualityComparer.Instance);
    private readonly CombatCostInputs _combatCosts = new();
    private SortRule? _activeRule;
    private (ulong Id, int Index) _dragOrigin;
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
        if (HandHooks.Awaiting(_hand).Contains(holder))
            _dragOrigin = (holder.GetInstanceId(), holder.GetIndex());
        if (_activeRule == null) return;
        _order.Remove(holder);
        _inputs.Remove(holder);
    }

    internal void RestoreDragSlots(NHandCardHolder holder)
    {
        if (_dragOrigin.Id != holder.GetInstanceId()) return;
        var (_, index) = _dragOrigin;
        _dragOrigin = default;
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

    // Hover and focus run RefreshLayout too. Combat and label changes invalidate global costs.
    private bool IsCurrent()
    {
        if (_dirty || !_combatCosts.IsCurrent()) return false;
        foreach (var (holder, previous) in _inputs)
            if (!previous.Matches(SortableModel(holder))) return false;
        return true;
    }

    internal bool Arrange(SortRule? rule)
    {
        if (_activeRule == rule && (rule == null || IsCurrent())) return false;

        var children = _container.GetChildren();
        var holders = children.OfType<NHandCardHolder>().ToArray();
        CaptureInputs(holders, rule);

        _activeRule = rule;
        var targets = _order.Arrange(holders, rule == null ? null : holder => _inputs[holder].Key,
            holder => _inputs[holder].IsSortable);
        if (rule == null) _order.Clear();
        bool moved = PlaceCards(children, targets);
        _dirty = false;
        return moved;
    }

    private void CaptureInputs(NHandCardHolder[] holders, SortRule? rule)
    {
        _inputs.Clear();
        CardModel? handCard = null;
        if (rule.HasValue)
        {
            foreach (var holder in holders)
            {
                var model = SortableModel(holder);
                _inputs.Add(holder, new SortInput(model, rule.Value));
                if (model is { IsMutable: true }) handCard ??= model;
            }
        }
        _combatCosts.Capture(handCard);
    }

    private static CardModel? SortableModel(NHandCardHolder holder)
    {
        if (!holder.Visible || holder.CardNode is not { Visibility: ModelVisibility.Visible } node) return null;

        // The model knows the cost while its label is still rolling.
        var tween = HandHooks.CostTween(node);
        return GodotObject.IsInstanceValid(tween) && tween!.IsRunning() ? null : node.Model;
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
        _combatCosts.Capture(null);
    }
}
