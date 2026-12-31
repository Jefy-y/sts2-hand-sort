using Godot;
using MegaCrit.Sts2.Core.Helpers;

namespace HandSort;

// Only Hand Sort inherits this theme. The game's textures are shared, never edited.
internal static class SortTheme
{
    internal const string Toggle = "SortToggle", Rule = "SortRule", Keywords = "SortKeywords";
    internal const string First = "SortFirst", Row = "SortRow", Other = "SortOther";
    internal const string RowAction = "SortRowAction", Grip = "SortGrip";
    internal const string AddRule = "AddSortRule", AddKeyword = "AddKeyword", Done = "SortDone";
    internal static readonly Color Ink = new("131f2e");

    internal static Theme Create(Control? endTurn, Font font)
    {
        var theme = new Theme();
        var frame = endTurn?.GetNodeOrNull<TextureRect>("Visuals/Image")?.Texture;
        var outline = endTurn?.GetNodeOrNull<Label>("Visuals/Label")?.GetThemeColor("font_outline_color") ?? Ink;
        foreach (string type in new[] { "Label", "Button" })
        {
            theme.SetFont("font", type, font);
            theme.SetColor("font_color", type, SortGlyphs.Ivory);
            theme.SetColor("font_outline_color", type, outline);
            theme.SetConstant("outline_size", type, type == "Label" ? 5 : 6);
        }
        theme.SetFont("normal_font", "RichTextLabel", font);
        theme.SetColor("default_color", "RichTextLabel", SortGlyphs.Muted);
        theme.SetColor("font_outline_color", "RichTextLabel", outline);
        theme.SetConstant("outline_size", "RichTextLabel", 5);
        foreach (string state in new[] { "hover", "pressed", "hover_pressed", "focus" })
            theme.SetColor($"font_{state}_color", "Button", SortGlyphs.Ivory);
        theme.SetColor("font_disabled_color", "Button", SortGlyphs.Muted);
        var focus = Flat("00000000", "ffdf86", 2, 7);
        focus.SetExpandMarginAll(-4);
        theme.SetStylebox("focus", "Button", focus);

        MenuFrame(theme);
        Rows(theme);
        DoneButton(theme);
        MenuButtons(theme, "Button", 4);
        MenuButtons(theme, RowAction, 4);
        MenuButtons(theme, Grip, 4);
        MenuButtons(theme, "CheckBox", 12);
        MenuButtons(theme, AddRule, SortPicker.TitleLeft);
        MenuButtons(theme, AddKeyword, 40);
        Toolbar(theme, frame, Toggle, 6, 6);
        Toolbar(theme, frame, Rule, 17, 23);
        Toolbar(theme, frame, Keywords, 9, 24);
        if (endTurn?.GetNodeOrNull<TextureRect>("Visuals/Glow")?.Texture is { } glow)
        {
            var halo = CombatFrame(glow, new Color("ffda86df"));
            foreach (string type in new[] { Toggle, Rule, Keywords })
                theme.SetStylebox("focus", type, halo);
            theme.SetStylebox("focus", Done, CombatFrame(glow, new Color("ffda8680")));
        }
        return theme;
    }

    internal static Texture2D? Texture(string path)
    {
        if (!ResourceLoader.Exists(path)) return null;
        return ResourceLoader.Load(path) switch
        {
            Texture2D texture => texture,
            // Godot imports the game's quill cursor as an image.
            Image image => ImageTexture.CreateFromImage(image),
            _ => null
        };
    }

    internal static Texture2D? RuleIcon(SortRule rule, string? energyPrefix) => rule switch
    {
        SortRule.Type => Texture("res://images/packed/card_library/type_sort_other.png"),
        SortRule.Energy => EnergyIcon(energyPrefix),
        SortRule.Rarity => Texture("res://images/ui/reward_screen/reward_icon_rare.png"),
        SortRule.Keywords => Texture("res://images/packed/common_ui/cursor_quill.png"),
        _ => throw new ArgumentOutOfRangeException(nameof(rule))
    };

    private static Texture2D? EnergyIcon(string? prefix)
    {
        // The game resolves both atlas sprites and standalone orbs such as the Fool's.
        if (!string.IsNullOrEmpty(prefix) && Texture(EnergyIconHelper.GetPath(prefix)) is { } orb) return orb;
        return Texture(EnergyIconHelper.GetPath("colorless"));
    }

    private static void MenuFrame(Theme theme)
    {
        var panel = Texture("res://images/ui/hover_tip.png");
        if (panel == null)
        {
            theme.SetStylebox("panel", "Panel", Flat("202e36", "ab9060"));
            return;
        }

        // Preserve the hover tip's original corners and tint only the outer bevel.
        theme.SetStylebox("panel", "Panel", new StyleBoxTexture
        {
            Texture = panel,
            TextureMarginLeft = 55,
            TextureMarginTop = 43,
            TextureMarginRight = 91,
            TextureMarginBottom = 32
        });
        theme.SetStylebox("rim", "Panel", new StyleBoxTexture
        {
            Texture = panel,
            DrawCenter = false,
            ModulateColor = new Color(2.06f, 1.39f, 0.75f),
            TextureMarginLeft = 9,
            TextureMarginTop = 8,
            TextureMarginRight = 9,
            TextureMarginBottom = 8
        });
    }

    private static void Rows(Theme theme)
    {
        var item = Texture("res://images/ui/reward_screen/reward_item_button.png");
        AddRow(First, new("91b7a8"), "235849");
        AddRow(Row, new("97788a"), "2a4452");
        AddRow(Other, new("796980"), "1e3744");
        theme.SetStylebox("picked", "Panel", item == null ? Flat("694d2f", "ffdb87")
            : new StyleBoxTexture { Texture = item, ModulateColor = new Color(1.7f, 0.66f, 0.39f) });

        void AddRow(string name, Color tint, string fill)
        {
            theme.SetTypeVariation(name, "Panel");
            theme.SetStylebox("panel", name, item == null ? Flat(fill, "607983", 1)
                : new StyleBoxTexture { Texture = item, ModulateColor = tint });
        }
    }

    private static void DoneButton(Theme theme)
    {
        var done = Texture("res://images/ui/reward_screen/reward_skip_button.png");
        theme.SetTypeVariation(Done, "Button");
        AddDone("normal", "b5e0c7", "235849");
        AddDone("hover", "d7ffe1", "336d60");
        AddDone("pressed", "80b99e", "163a34");

        void AddDone(string state, string tint, string fill) => theme.SetStylebox(state, Done,
            done == null ? Flat(fill, "d2b474") : new StyleBoxTexture { Texture = done, ModulateColor = new Color(tint) });
    }

    private static void MenuButtons(Theme theme, string type, int left)
    {
        if (type is RowAction or Grip or AddRule or AddKeyword) theme.SetTypeVariation(type, "Button");
        var normal = new StyleBoxEmpty { ContentMarginLeft = left, ContentMarginRight = 6 };
        theme.SetStylebox("normal", type, normal);
        theme.SetStylebox("disabled", type, normal);
        var hover = Flat("79aca838", "8cb4b794", 1);
        if (type is RowAction or Grip)
        {
            // Keep both outlines inside the curved row artwork without shrinking the hit area.
            int radius = type == Grip ? 7 : 15;
            int inset = type == Grip ? 4 : 3;
            hover.SetCornerRadiusAll(radius);
            hover.SetExpandMarginAll(-inset);
            var focus = Flat("00000000", "ffdf86", 2, radius - 2);
            focus.SetExpandMarginAll(-inset - 2);
            theme.SetStylebox("focus", type, focus);
        }
        hover.ContentMarginLeft = left;
        hover.ContentMarginRight = 6;
        theme.SetStylebox("hover", type, hover);
        theme.SetStylebox("pressed", type, type == "CheckBox" ? normal : hover);
        theme.SetStylebox("hover_pressed", type, hover);
    }

    private static void Toolbar(Theme theme, Texture2D? frame, string type, int left, int right)
    {
        theme.SetTypeVariation(type, "Button");
        Box("normal", Colors.White, "273e49");
        Box("hover", new Color(1.3f, 1.3f, 1.3f), "34566b");
        Box("disabled", new Color("989da1"), "1e2530");
        if (type == Toggle)
        {
            Box("pressed", new Color(1.15f, 1.4f, 1.08f), "146250");
            Box("hover_pressed", new Color(1.42f, 1.68f, 1.32f), "187963");
        }
        else Box("pressed", new Color("bdcbd4"), "132230");

        void Box(string state, Color tint, string fill)
        {
            StyleBox box = frame == null ? Flat(fill, "c0a968") : CombatFrame(frame, tint);
            box.ContentMarginLeft = left;
            box.ContentMarginRight = right;
            box.ContentMarginTop = box.ContentMarginBottom = 4;
            theme.SetStylebox(state, type, box);
        }
    }

    private static StyleBoxTexture CombatFrame(Texture2D texture, Color tint)
    {
        // End Turn's face and focus glow have matching transparent margins.
        var size = texture.GetSize();
        var padding = size * new Vector2(45f / 512, 43f / 256);
        return new StyleBoxTexture
        {
            Texture = texture,
            RegionRect = new Rect2(padding, size - 2 * padding),
            ModulateColor = tint
        };
    }

    internal static StyleBoxFlat Flat(string fill, string edge, int border = 2, int radius = 4)
    {
        var style = new StyleBoxFlat { BgColor = new Color(fill), BorderColor = new Color(edge) };
        style.SetBorderWidthAll(border);
        style.SetCornerRadiusAll(radius);
        return style;
    }
}
