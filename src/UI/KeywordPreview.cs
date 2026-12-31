using Godot;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace HandSort;

// A sibling of the native slot number so the preview works with shortcuts hidden, too.
internal sealed class KeywordPreview : IDisposable
{
    private const int Width = 142, Height = 32;
    private readonly Control _container;
    private readonly Control? _endTurn;
    private readonly Dictionary<NHandCardHolder, (Label Label, KeywordGroup Group)> _markers =
        new(ReferenceEqualityComparer.Instance);
    private readonly List<Label> _visible = [];
    private readonly int[] _counts = new int[Enum.GetValues<KeywordGroup>().Length];
    private readonly StyleBoxFlat _background = SortTheme.Flat("1c2a32fa", "647c86", 1);
    private KeywordGroup? _highlight;

    internal KeywordPreview(NCombatUi ui)
    {
        _container = ui.Hand.CardHolderContainer;
        _endTurn = ui.EndTurnButton;
        _container.ChildExitingTree += OnExit;
    }

    internal int Count(KeywordGroup group) => _counts[(int)group];

    internal void Refresh(SortPreferences preferences, KeywordText text, Font font, HandView? view)
    {
        Array.Clear(_counts);
        _visible.Clear();
        for (int i = 0; i < _container.GetChildCount(); i++)
        {
            if (_container.GetChild(i) is not NHandCardHolder holder) continue;
            var (label, previous) = _markers.GetValueOrDefault(holder);
            if (!holder.Visible || holder.CardNode is not { Visibility: ModelVisibility.Visible, Model: { } card })
            {
                label?.Hide();
                continue;
            }
            var group = view?.GroupFor(holder) ?? SortInput.GroupFor(card, preferences);
            _counts[(int)group]++;
            if (!preferences.Enabled || holder.GetNodeOrNull<Label>("HandIndex") is not { } number)
            {
                label?.Hide();
                continue;
            }

            if (label == null || !label.Visible || previous != group || view == null)
            {
                label ??= CreateLabel(holder);
                _markers[holder] = (label, group);
                label.AddThemeFontOverride("font", font);
                label.Size = new(Width, Height);
                SortCaption.Set(label, text.Name(group, compact: true), 19);
                float width = font.GetStringSize(label.Text, fontSize: label.GetThemeFontSize("font_size")).X;
                label.Size = new(Math.Min(width + 18, Width), Height);
                label.Show();
            }
            _visible.Add(label);
            // Moving Other cards can change a group's color without changing its name.
            var color = SortGlyphs.GroupColor(preferences, group);
            if (label.GetThemeColor("font_color") != color) label.AddThemeColorOverride("font_color", color);
            label.Position = number.Position + new Vector2((number.Size.X - label.Size.X) / 2, -Height - 3);
        }
        FitRightEdge();
        Highlight(_highlight);
    }

    private Label CreateLabel(NHandCardHolder holder)
    {
        var label = new Label
        {
            Name = "HandSortGroup",
            AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
            ClipText = true,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        holder.AddChild(label);
        label.AddThemeStyleboxOverride("normal", _background);
        label.AddThemeColorOverride("font_outline_color", SortTheme.Ink);
        label.AddThemeConstantOverride("outline_size", 4);
        return label;
    }

    // The last card in a full fan tilts toward End Turn. Measure the final slots, even
    // during an animation, and shift only the tags that run into the button or each other.
    private void FitRightEdge()
    {
        int count = _visible.Count;
        // HandPosHelper has no coordinates for larger hands from other mods.
        if (_endTurn == null || count is 0 or > 10) return;
        float limit = (_container.GetGlobalTransform().AffineInverse() * _endTurn.GlobalPosition).X - 8;
        for (int i = count - 1; i >= 0; i--)
        {
            var label = _visible[i];
            var slot = new Transform2D(Mathf.DegToRad(HandPosHelper.GetAngle(count, i)),
                HandPosHelper.GetScale(count), 0, HandPosHelper.GetPosition(count, i));
            float right = (slot * (label.Position + Vector2.Right * label.Size.X)).X;
            if (right <= limit) break;
            label.Position -= Vector2.Right * ((right - limit) / slot.X.X);
            limit = (slot * (label.Position + Vector2.Down * label.Size.Y)).X - 4;
        }
    }

    internal void Highlight(KeywordGroup? group)
    {
        _highlight = group;
        foreach (var (label, current) in _markers.Values)
            label.Modulate = group == null || current == group ? Colors.White : new Color(0.7f, 0.7f, 0.7f, 0.7f);
    }

    internal void Hide()
    {
        _highlight = null;
        _visible.Clear();
        foreach (var (label, _) in _markers.Values) label.Hide();
    }

    private void OnExit(Node node)
    {
        if (node is NHandCardHolder holder && _markers.Remove(holder, out var marker)) Release(marker.Label);
    }

    public void Dispose()
    {
        if (GodotObject.IsInstanceValid(_container)) _container.ChildExitingTree -= OnExit;
        foreach (var (label, _) in _markers.Values) Release(label);
        _markers.Clear();
    }

    private static void Release(Label label)
    {
        if (!GodotObject.IsInstanceValid(label)) return;
        label.Hide();
        label.QueueFree();
    }
}
