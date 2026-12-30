using Godot;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;

namespace HandSort;

// A draw can pause for a reshuffle before the first new holder exists.
// Once the draw ends, the hand may still be moving to its sorted slots.
internal sealed class PlayGuard(SceneTree tree, HandView view) : IDisposable
{
    private readonly List<Task> _pending = [];
    private bool _enabled, _watching;

    internal bool BlocksPlay => _enabled && _watching;

    internal void TrackDrawOrShuffle(Task task)
    {
        // The player can enable protection in the middle of a shuffle.
        _pending.Add(task);
        Watch();
    }

    internal void OnCostRoll(NHandCardHolder holder)
    {
        if (_enabled && view.IsRollingHandCost(holder)) Watch();
    }

    internal void OnLayout(SortPreferences preferences, bool slotsChanged)
    {
        bool wasEnabled = _enabled;
        _enabled = preferences.Enabled && preferences.BlockWhileSorting;
        if (!_enabled) return;
        // Enabling the checkbox creates the first snapshot, even if every card is at rest.
        if ((wasEnabled ? slotsChanged : !view.SlotsSettled()) || view.WaitingForCost()) Watch();
    }

    // The fan closes during pickup, but the game reserves the shortcut until commit.
    // A quick play can release it before the next card is in place.
    internal void AfterPlay()
    {
        if (_enabled && !_watching && !view.SlotsSettled()) Watch(returnHeldCard: false);
    }

    private void Watch(bool returnHeldCard = true)
    {
        if (_watching) return;
        _watching = true;
        tree.ProcessFrame += CheckLayout;
        if (_enabled && returnHeldCard) view.ReturnHeldCard();
    }

    private void CheckLayout()
    {
        _pending.RemoveAll(task => task.IsCompleted);
        if (_pending.Count != 0) return;
        if (_enabled && (view.WaitingForCost() || !view.SlotsSettled())) return;
        Stop();
    }

    private void Stop()
    {
        if (!_watching) return;
        _watching = false;
        tree.ProcessFrame -= CheckLayout;
    }

    public void Dispose()
    {
        Stop();
        _pending.Clear();
    }
}
