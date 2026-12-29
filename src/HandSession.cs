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
    private readonly SortControl _control;
    private bool _disposed, _scheduled, _refreshing;

    internal HandSession(NCombatUi ui)
    {
        Ui = ui;
        _view = new HandView(ui.Hand);
        _control = new SortControl(ui, Toggle, Choose, CanInteract);
        _control.Update(_preferences.Enabled, _preferences.Rule);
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

    private void Toggle() => SetPreferences(_preferences with { Enabled = !_preferences.Enabled });

    private void Choose(SortRule rule) => SetPreferences(_preferences with { Rule = rule });

    private void SetPreferences(SortPreferences next)
    {
        bool updateHand = _preferences.Enabled || next.Enabled;
        _preferences = next;
        _control.Update(next.Enabled, next.Rule);
        if (updateHand) Refresh();
        next.Save();
    }

    internal void BeforeLayout() => Apply(requestLayout: false);

    internal void BeforeReturn(NHandCardHolder holder)
    {
        _view.RestoreDragSlots(holder);
        BeforeLayout();
    }

    // Multiple cards may update in one state change. Wait for that batch before moving nodes.
    internal void RequestRefresh()
    {
        if (_disposed || !_preferences.Enabled) return;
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
        _refreshing = true;
        try
        {
            bool moved = _view.Arrange(_preferences.Enabled ? _preferences.Rule : null);
            if (moved && requestLayout) HandHooks.Layout(Ui.Hand);
        }
        finally { _refreshing = false; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _history.Changed -= _view.Invalidate;
        _control.Dispose();
        _view.Dispose();
    }
}
