using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Nodes.Pooling;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Test;
using MegaCrit.Sts2.Core.Unlocks;

// Mount the local game's scenes in the isolated engine. The HUD, hand, card commands
// and animations are native. The outer application and its optional services are stubbed.
internal static class CombatScene
{
    internal static readonly Harmony Fixture = new("HandSortCheck.Fixture");

    private static NodePool<NCard> _pool = null!;

    internal static (NCombatUi Ui, CombatState State, Player Local, Player Peer) Create(SceneTree tree, string language)
    {
        ConfigureViewport(tree.Root);

        // Stable uses the built-in offline platform. Later builds expose a test override.
        if (AccessTools.Property(typeof(PlatformUtil), "StrategyForTest") is { } strategy)
            strategy.SetValue(null, DispatchProxy.Create(strategy.PropertyType, typeof(OfflinePlatform)));
        var saves = new SaveManager(new MockCloudGodotFileIo("mock"), true);
        SaveManager.MockInstanceForTesting(saves);
        MegaCrit.Sts2.Core.Modding.AssemblyInfo.Init();
        ModelDb.Init();
        ModelIdSerializationCache.Init();
        ModelDb.InitIds();
        MessageTypes.Initialize();
        MegaCrit.Sts2.Core.GameActions.Multiplayer.ActionTypes.Initialize();
        AccessTools.Field(typeof(SaveManager), "_currentProfileId").SetValue(saves, 1);
        saves.InitSettingsDataForTest();
        saves.InitPrefsDataForTest();
        saves.InitProgressData();

        Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(NGame).Assembly);
        var pack = System.Environment.GetEnvironmentVariable("HAND_SORT_PACK");
        if (pack == null || !ProjectSettings.LoadResourcePack(pack, false))
            throw new InvalidOperationException("Missing game resource pack.");
        saves.SettingsSave.Language = language;
        LocManager.Initialize();
        var hotkeys = new NHotkeyManager();
        AccessTools.Property(typeof(NHotkeyManager), "InstanceForTest")?.SetValue(null, hotkeys);
        AccessTools.Property(typeof(NModalContainer), "Instance").SetValue(null, new NModalContainer());

        var net = new NetSingleplayerGameService();
        LocalContext.NetId = net.NetId;
        var local = Player.CreateForNewRun<Ironclad>(UnlockState.all, net.NetId);
        var peer = Player.CreateForNewRun<Silent>(UnlockState.all, 202);
        var state = CreateRun([local, peer]);
        RunManager.Instance.SetUpTest(state, net, false, true);
        RunManager.Instance.GenerateRooms();
        var combat = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), state);
        state.PushRoom(combat);
        var cs = combat.CombatState;
        if (cs.Players.Count == 0)
        {
            cs.AddPlayer(local);
            cs.AddPlayer(peer);
        }
        cs.AddCreature(cs.CreateCreature(ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, null));
        CombatManager.Instance.SetUpCombat(cs);
        var turn = AccessTools.Field(typeof(CombatManager), "_turnState").GetValue(CombatManager.Instance)!;
        Set(turn, "IsInProgress", true);
        Set(local.PlayerCombatState!, "Phase", PlayerTurnPhase.Play);
        local.PlayerCombatState!.Energy = 3;

        Stub(typeof(NGame), "_EnterTree", "_Ready", "_Process", "_ExitTree", "_Input", "_UnhandledInput", "_Notification");
        Stub(typeof(NRun), "_Ready", "_Process", "_ExitTree");
        Stub(typeof(NCombatRoom), "_Ready", "_EnterTree", "_ExitTree", "_Process");
        // The isolated scene has no hover-tip layer or sound player.
        Stub(typeof(NCardHolder), "CreateHoverTips");
        Fixture.Patch(AccessTools.Method(typeof(SfxCmd), "Play", [typeof(string), typeof(float)]),
            prefix: new HarmonyMethod(typeof(CombatScene), nameof(Skip)));
        var game = new NGame();
        Set(game, "InputManager", new NInputManager());
        Set(game.InputManager, "ControllerManager", new NControllerManager());
        Set(game, "CursorManager", new NCursorManager());
        Set(game, "HotkeyManager", hotkeys);
        AccessTools.Property(typeof(NGame), "Instance").SetValue(null, game);

        var scenes = new NSceneContainer();
        var rooms = new NSceneContainer();
        var room = new NCombatRoom();
        var run = new NRun();
        Set(game, "RootSceneContainer", scenes);
        AccessTools.Field(typeof(NRun), "_roomContainer").SetValue(run, rooms);
        Set(run, "GlobalUi", new NGlobalUi());
        Set(run.GlobalUi, "Overlays", new NOverlayStack());
        Set(run.GlobalUi, "CapstoneContainer", new NCapstoneContainer());
        Set(run.GlobalUi, "MapScreen", new NMapScreen());
        Set(run.GlobalUi, "TargetManager", GD.Load<PackedScene>("res://scenes/ui/target_manager.tscn").Instantiate<NTargetManager>());
        scenes.SetCurrentScene(run);
        run.AddChild(rooms);
        rooms.SetCurrentScene(room);
        run.AddChild(run.GlobalUi.TargetManager);
        // The scene omits creature art. Give shuffle effects a parent for animation and cleanup.
        var effects = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        Set(room, "CombatVfxContainer", effects);
        room.AddChild(effects);
        Fixture.Patch(AccessTools.Method(typeof(Creature), "GetVfxContainer"),
            postfix: new HarmonyMethod(typeof(CombatScene), nameof(AttachEffects)));
        var ui = GD.Load<PackedScene>("res://scenes/combat/combat_ui.tscn").Instantiate<NCombatUi>();
        Set(room, "Ui", ui);
        room.AddChild(ui);
        foreach (var node in new Control[] { game, scenes, run, rooms, room, ui })
            node.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _pool = NodePool.Init<NCard>("res://scenes/cards/card.tscn", 0);
        game.AddChild(scenes);
        tree.Root.AddChild(game);
        ui.Activate(cs);
        return (ui, cs, local, peer);
    }

    private static RunState CreateRun(Player[] players)
    {
        ActModel[] acts = [ModelDb.Act<Overgrowth>().ToMutable(), ModelDb.Act<Hive>().ToMutable(),
            ModelDb.Act<Glory>().ToMutable()];
        // 0.115.0 adds a boolean before the ascension level. Keep both game builds testable.
        var create = AccessTools.DeclaredMethod(typeof(RunState), nameof(RunState.CreateForNewRun));
        object[] args = create.GetParameters().Length == 6
            ? [players, acts, Array.Empty<ModifierModel>(), GameMode.Standard, 0, "HANDSORT"]
            : [players, acts, Array.Empty<ModifierModel>(), GameMode.Standard, false, 0, "HANDSORT"];
        return (RunState)create.Invoke(null, args)!;
    }

    private static void ConfigureViewport(Window root)
    {
        root.Size = new(1920, 1080);
        root.ContentScaleSize = root.Size;
        root.ContentScaleMode = Window.ContentScaleModeEnum.Viewport;

        // The native input handlers also check the game's debug actions.
        string[] actions = ["debug_hide_combat_ui", "debug_hide_hand", "debug_hide_hp_bars",
            "debug_hide_intents", "debug_hide_mp_intents", "debug_hide_mp_targeting",
            "debug_hide_play_container", "debug_hide_targeting_ui", "debug_hide_text_vfx", "debug_slow_rewards"];
        foreach (var action in actions)
            if (!InputMap.HasAction(action)) InputMap.AddAction(action);
    }

    internal static async Task Close(SceneTree tree)
    {
        var game = NGame.Instance!;
        var global = NRun.Instance!.GlobalUi;
        Node?[] detached = [global.Overlays, global.CapstoneContainer, global.MapScreen, global,
            NModalContainer.Instance, NHotkeyManager.Instance, game.InputManager.ControllerManager,
            game.InputManager, game.CursorManager];
        game.Free();
        foreach (var node in detached)
            if (GodotObject.IsInstanceValid(node)) node!.Free();
        // QueueFreeSafely returns detached cards to the pool on a deferred call.
        // Drain those returns before freeing the pool itself.
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        var inUse = (HashSet<NCard>)AccessTools.Field(_pool.GetType(), "_usedObjects").GetValue(_pool)!;
        foreach (var card in inUse.Concat(_pool.DebugFreeObjects).ToArray())
            if (GodotObject.IsInstanceValid(card)) card.Free();
        PreloadManager.Cache.UnloadMissedCacheAssets();
    }

    private static void Set(object node, string name, object value) =>
        AccessTools.Property(node.GetType(), name).SetValue(node, value);

    private static bool Skip() => false;

    private static void AttachEffects(ref Control? __result) => __result ??= NCombatRoom.Instance?.CombatVfxContainer;

    private static void Stub(Type type, params string[] methods)
    {
        foreach (string name in methods)
            if (type.GetMethod(name, AccessTools.allDeclared) is { } method)
                Fixture.Patch(method, prefix: new HarmonyMethod(typeof(CombatScene), nameof(Skip)));
    }

    public class OfflinePlatform : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? target, object?[]? args) => target?.Name switch
        {
            "GetLocalPlayerId" => LocalContext.NetId!.Value,
            "GetPlayerName" => "Player" + args![0],
            "GetPlatformBranch" => default(PlatformBranch),
            "SetRichPresence" or "ClearRichPresence" or "SetRichPresenceValue" => null,
            _ => throw new InvalidOperationException($"Unexpected platform request {target?.Name}")
        };
    }
}
