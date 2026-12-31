using Godot;

namespace HandSort;

// Draw the small symbols in the game's coordinate space so they don't depend on font coverage.
internal static class SortGlyphs
{
    internal static readonly Color Gold = new("ffda86"), Muted = new("b9ced9"), Mint = new("9cebd2"),
        Ivory = new("fff6e2");

    internal static Color GroupColor(SortPreferences preferences, KeywordGroup group)
    {
        if (group == KeywordGroup.Other) return Ivory;
        return preferences.Groups.IndexOf(group) < preferences.Groups.IndexOf(KeywordGroup.Other) ? Mint : Gold;
    }

    internal static void Arrow(CanvasItem canvas, Vector2 center, bool descending, Color color)
    {
        int sign = descending ? -1 : 1;
        canvas.DrawLine(center + new Vector2(0, 7), center - new Vector2(0, 7), color, 2.2f, true);
        canvas.DrawPolyline([center + new Vector2(-4, -sign), center + new Vector2(0, -7 * sign),
            center + new Vector2(4, -sign)], color, 2.2f, true);
    }

    internal static void Chevron(Button button, Texture2D? icon, Vector2 center, bool open)
    {
        if (icon == null)
        {
            float y = open ? 2.5f : -2.5f;
            button.DrawPolyline([center + new Vector2(-4, y), center - new Vector2(0, y),
                center + new Vector2(4, y)], Muted, 2, true);
            return;
        }
        button.DrawSetTransform(center, open ? Mathf.Pi / 2 : -Mathf.Pi / 2);
        button.DrawTextureRect(icon, new Rect2(-6, -6, 12, 12), false);
        button.DrawSetTransform(Vector2.Zero);
    }

    internal static void Direction(Button button, Texture2D? icon, bool descending)
    {
        if (icon == null)
        {
            Arrow(button, button.Size / 2, descending, Gold);
            return;
        }
        button.DrawSetTransform(button.Size / 2, 0, new(1, descending ? 1 : -1));
        button.DrawTextureRect(icon, new Rect2(-13, -9, 26, 18), false, Gold);
        button.DrawSetTransform(Vector2.Zero);
    }

    internal static void Cross(Button button, Color? tint = null)
    {
        var color = button.Disabled ? new Color("637f80") : tint ?? Muted;
        var center = button.Size / 2;
        var a = new Vector2(6, 6);
        var b = a.Orthogonal();
        button.DrawLine(center - a, center + a, color, 2.3f, true);
        button.DrawLine(center - b, center + b, color, 2.3f, true);
    }

    internal static void Grip(Button button)
    {
        var mid = button.Size / 2;
        for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x += 2)
                button.DrawCircle(mid + new Vector2(x * 3.7f, y * 7), 2.1f, Muted, true, -1, true);
    }

    internal static void Plus(Button button)
    {
        var center = new Vector2(20, button.Size.Y / 2);
        button.DrawLine(center - Vector2.Up * 7, center + Vector2.Up * 7, Mint, 2.4f, true);
        button.DrawLine(center - Vector2.Right * 7, center + Vector2.Right * 7, Mint, 2.4f, true);
    }

    internal static void Diamond(CanvasItem canvas, Vector2 center, Color color, float radius = 5) =>
        canvas.DrawColoredPolygon([center - Vector2.Up * radius, center + Vector2.Right * radius,
            center + Vector2.Up * radius, center - Vector2.Right * radius], color);

    internal static void Rule(Control button, SortRule rule, Vector2 center)
    {
        button.DrawSetTransform(center);
        switch (rule)
        {
            case SortRule.Type:
                button.DrawPolyline([new(2, 8), new(-7, 10), new(-10, -4), new(-1, -6)], Gold, 1.6f, true);
                button.DrawColoredPolygon([new(-2, -11), new(10, -8), new(7, 8), new(-5, 5)], new("ffe3ae"));
                Diamond(button, new(3, -2), new("8a4e36"), 3.5f);
                break;
            case SortRule.Energy:
                button.DrawColoredPolygon([new(-2, -11), new(9, -11), new(2, -3), new(10, -3),
                    new(-7, 12), new(-3, 2), new(-10, 2)], new("ffbd49"));
                button.DrawColoredPolygon([new(-2, -11), new(6, -11), new(-2, 0), new(-8, 0)], new("fff3ae"));
                break;
            case SortRule.Rarity:
                button.DrawColoredPolygon([new(-11, -3), new(-6, -9), new(6, -9), new(11, -3), new(0, 10)],
                    new("c899ec"));
                button.DrawColoredPolygon([new(-11, -3), new(11, -3), new(0, 10)], new("8759b4"));
                button.DrawColoredPolygon([new(-4, -3), new(4, -3), new(0, 10)], new("af7cda"));
                button.DrawColoredPolygon([new(-4, -3), new(0, -9), new(4, -3)], new("f6dbff"));
                break;
            case SortRule.Keywords:
                button.DrawColoredPolygon([new(-11, 1), new(0, -10), new(10, -10), new(10, 0), new(-1, 11)],
                    new("94dfe5"));
                button.DrawCircle(new(5, -5), 2.5f, new("255267"), true, -1, true);
                break;
        }
        button.DrawSetTransform(Vector2.Zero);
    }

    internal static void Pencil(Button button)
    {
        button.DrawSetTransform(new(button.Size.X - 68, 23));
        button.DrawPolyline([new(-8, 8), new(-7, 3), new(4, -8), new(8, -4), new(-3, 7), new(-8, 8)],
            Gold, 1.5f, true);
        button.DrawLine(new(1, -5), new(5, -1), Gold, 1.5f, true);
        button.DrawLine(new(-7, 3), new(-3, 7), Gold, 1.5f, true);
        button.DrawSetTransform(Vector2.Zero);
    }
}
