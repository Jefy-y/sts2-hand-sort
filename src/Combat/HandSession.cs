using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;

namespace HandSort;

internal sealed class HandSession : IDisposable
{
    // Keep the preference across combats, never the hand or its holders.
    private static SortPreferences _preferences = SortPreferences.Load();

    internal NCombatUi Ui { get; }
    private readonly CombatHistory _history = CombatManager.Instance.History;
    private readonly HandView _view;
    private readonly PlayGuard _guard;
    private readonly SortControl _control;
    private bool _disposed, _scheduled, _refreshing;

    internal HandSession(NCombatUi ui)
    {
        Ui = ui;
        _view = new HandView(ui.Hand);
        _guard = new PlayGuard(ui.GetTree(), _view);
        _control = new SortControl(ui, SetPreferences, CanInteract);
        _control.Update(_preferences);
        // History-dependent costs can change a frame before the HUD gets its combat update.
        _history.Changed += _view.Invalidate;
    }

    private bool CanInteract()
    {
        var hand = Ui.Hand;
        return !_disposed && hand.CurrentMode == NPlayerHand.Mode.Play &&
            !CombatManager.Instance.IsOverOrEnding &&
            NCombatRoom.Instance is { } room && ActiveScreenContext.Instance.IsCurrent(room) &&
            !NTargetManager.Instance.IsInSelection && Ui.PlayQueue.GetChildCount() == 0 &&
            HandHooks.Awaiting(hand).Count == 0 && HandHooks.CanPlay(hand);
    }

    private void SetPreferences(SortPreferences next)
    {
        bool updateHand = _preferences.Enabled || next.Enabled;
        _preferences = next;
        _control.Update(next);
        if (updateHand || _control.EditingKeywords) Refresh();
        next.Save();
    }

    internal void BeforeLayout() => Apply(requestLayout: false);

    internal bool BlocksPlay => _guard.BlocksPlay;

    // Keyword changes can also change Energy through discounts such as Veilpiercer.
    internal bool TracksKeywordChanges =>
        (_preferences.Enabled && (_preferences.HasKeywords || _preferences.HasEnergy)) || _control.EditingKeywords;

    internal void TrackDrawOrShuffle(Task task) => _guard.TrackDrawOrShuffle(task);

    internal void OnCostRoll(NHandCardHolder holder) => _guard.OnCostRoll(holder);

    internal void AfterPlay() => _guard.AfterPlay();

    internal void BeforeReturn(NHandCardHolder holder)
    {
        _view.RestoreDragSlots(holder);
        BeforeLayout();
    }

    // Multiple cards may update in one state change. Wait for that batch before moving nodes.
    internal void RequestRefresh()
    {
        if (_disposed || (!_preferences.Enabled && !_control.EditingKeywords)) return;
        _view.Invalidate();
        if (_scheduled || _refreshing) return;
        _scheduled = true;
        Callable.From(Refresh).CallDeferred();
    }

    internal void Refresh()
    {
        _scheduled = false;
        Apply(requestLayout: true);
    }

    private void Apply(bool requestLayout)
    {
        if (_disposed || _refreshing) return;
        (bool Moved, bool SlotsChanged) layout;
        _refreshing = true;
        try
        {
            layout = _view.Arrange(_preferences);
            if (layout.Moved && requestLayout) HandHooks.Layout(Ui.Hand);
            if (_control.EditingKeywords) _control.RefreshGroups(_view);
        }
        finally { _refreshing = false; }
        // Returning a held card can synchronously request another layout.
        _guard.OnLayout(_preferences, layout.SlotsChanged);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _history.Changed -= _view.Invalidate;
        _control.Dispose();
        _guard.Dispose();
        _view.Dispose();
    }
}
