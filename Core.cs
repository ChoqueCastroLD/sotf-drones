using System.Reflection;
using RedLoader;
using RedLoader.Utils;
using Sons.Ai.Vail;
using SonsSdk;
using SonsSdk.Networking;
using TheForest.Utils;
using UnityEngine;

namespace Drones;

// Start and stop, the frame ticks, who is playing, and a few world helpers.
public static class Core
{
    public static bool InGame;
    // A dedicated server: no player, no camera, no screen. It keeps the drones and answers the players.
    public static bool Ds => LoaderEnvironment.IsDedicatedServer;
    // Set when a world has started (the server has no player to wait for).
    public static bool Started;
    public static bool Host => !Net.Client;
    public static readonly List<(ulong id, Transform t)> Players = new();
    static HarmonyLib.Harmony _h;
    static LemonAction _upd, _late;
    static LemonAction<ESonsScene> _scene;
    static float _nextPlayers;
    static readonly HashSet<string> Seen = new();

    public static void Boot()
    {
        if (AppDomain.CurrentDomain.GetData("drones.stop") is Action old) try { old(); } catch (Exception e) { RLog.Error(e); }
        _h = new HarmonyLib.Harmony("drones");
        _h.PatchAll(typeof(Core).Assembly);
        Packets.Register(Net.Event);
        _upd = () => Safe(Tick);
        _late = () => Safe(Late);
        _scene = s => { if (s != ESonsScene.Game) { Started = false; Leave(); Fleet.Saved = null; } };
        GlobalEvents.OnUpdate.Subscribe(_upd);
        GlobalEvents.OnLateUpdate.Subscribe(_late);
        SdkEvents.OnSonsSceneInitialized.Subscribe(_scene);
        AppDomain.CurrentDomain.SetData("drones.stop", (Action)Stop);
    }

    static void Stop()
    {
        Leave();
        GlobalEvents.OnUpdate.Unsubscribe(_upd);
        GlobalEvents.OnLateUpdate.Unsubscribe(_late);
        SdkEvents.OnSonsSceneInitialized.Unsubscribe(_scene);
        Packets.Unregister(Net.Event);
        _h?.UnpatchSelf();
    }

    public static void Log(object o) => RLog.Msg("[Drones] " + o);

    public static void Err(Exception e)
    {
        if (Seen.Add(e.Message)) RLog.Error("[Drones] " + e);
    }

    static void Safe(Action a)
    {
        try { a(); }
        catch (Exception e) { Err(e); }
    }

    // A server has no player to wait for, but the world it starts with has no ground for a while yet: the drones it
    // puts back would fall through. (Asked twice a second, only until it is there.)
    static float _groundAt;
    static bool GroundReady()
    {
        if (Time.time < _groundAt) return false;
        _groundAt = Time.time + 0.5f;
        return Terrain.activeTerrain && Physics.Raycast(new Vector3(0, 1000, 0), Vector3.down, 2000, Solid, QueryTriggerInteraction.Ignore);
    }

    static void Enter()
    {
        InGame = true;
        // Each step on its own: one that fails on an odd PC must not leave the others (the saved drones, the island
        // props, the trees, the guest's hello) undone for the whole session.
        Safe(RefreshPlayers);
        if (Ds) Safe(Items.Register);
        else Safe(Items.Init);
        Safe(Fleet.Open);
        Safe(Props.Scan);
        if (!Ds) Safe(Fx.Preload);
        Safe(Trees.Build);
        if (Net.Client) Safe(Net.Hello);
    }

    static void Leave()
    {
        if (!InGame) return;
        InGame = false;
        Pilot.Reset();
        Eyes.Clear();
        Fleet.Close();
        Trees.Close();
        Hand.Clear();
        Osd.Clear();
        Legend.Clear();
        Fx.Clear();
        Payload.Clear();
        Props.Clear();
        Net.Clear();
    }

    static void Tick()
    {
        if (!InGame)
        {
            if (Ds ? Started && GroundReady() : LocalPlayer.IsInWorld && LocalPlayer.Transform) Enter();
            return;
        }
        if (Ds)
        {
            if (Time.time >= _nextPlayers) RefreshPlayers();
            Fleet.Tick();
            Eyes.Tick();
            return;
        }
        if (!LocalPlayer.Transform) return;
        if (Time.time >= _nextPlayers) RefreshPlayers();
        Items.Tick();
        Pilot.Tick();
        Fleet.Tick();
        Eyes.Tick();
        Payload.Tick();
    }

    static void Late()
    {
        if (!InGame || Ds || !LocalPlayer.Transform) return;
        Fleet.Late();
        Pilot.Late();
        Hand.Tick();
        Osd.Tick();
        Legend.Tick();
    }

    static void RefreshPlayers()
    {
        _nextPlayers = Time.time + 0.5f;
        Players.Clear();
        var me = Ds ? null : LocalPlayer.Transform;
        if (me) Players.Add((Net.Me, me));
        if (!Net.Online || !PlayerTracker.Instance) return;
        foreach (var p in PlayerTracker.Instance.AllPlayers)
            if (p && (!me || p.transform.Pointer != me.Pointer) && Net.IdOf(p.transform) is var pid && pid != 0) Players.Add((pid, p.transform));
    }

    public static Transform PlayerById(ulong id)
    {
        foreach (var p in Players) if (p.id == id && p.t) return p.t;
        return null;
    }

    public static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

    public static float TerrainY(Vector3 p) => Terrain.activeTerrain is { } t ? t.SampleHeight(p) + t.transform.position.y : p.y - 50;

    // Where the water surface is above this spot, or -inf on dry land.
    public static float WaterTop(Vector3 p)
    {
        var g = new Vector3(p.x, TerrainY(p) + 0.05f, p.z);
        var d = Sons.Physics.WaterUtilities.WorldPositionDepthInWater(g, false);
        return d > 0.05f ? g.y + d : float.NegativeInfinity;
    }

    static int _solid = -1, _creatures = -1;

    // What a drone can fly into that lives: the creatures (the players are not on it).
    public static int Creatures => _creatures != -1 ? _creatures : _creatures = LayerMask.GetMask("Character");

    // What a drone bumps into: the world and buildings, not players, creatures, pickups, triggers or water.
    public static int Solid
    {
        get
        {
            if (_solid != -1) return _solid;
            var m = ~0;
            foreach (var n in new[] { "Player", "Character", "CharacterTrigger", "PickUp", "ImpactDetect", "Pusher", "Grab", "Water", "UI", "TransparentFX", "Ignore Raycast", "CullingNone", "PlayerCollisionOnly", "Inventory" })
            {
                var l = LayerMask.NameToLayer(n);
                if (l >= 0) m &= ~(1 << l);
            }
            return _solid = m;
        }
    }
}

// Numbers worth trying out with the game open: drones_tune <Class.Field> <value>.
public static class Tunables
{
    public static void Set(string args)
    {
        var w = (args ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w.Length < 2) { Core.Log("drones_tune <Class.Field> <value...>"); return; }
        var dot = w[0].LastIndexOf('.');
        var type = typeof(Core).Assembly.GetTypes().FirstOrDefault(t => t.Name == w[0][..dot]);
        var f = type?.GetField(w[0][(dot + 1)..], BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (f == null) { Core.Log("no field " + w[0]); return; }
        var v = w.Skip(1).Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        object value = f.FieldType == typeof(Vector3) ? new Vector3(v[0], v[1], v.Length > 2 ? v[2] : 0)
            : f.FieldType == typeof(Vector2) ? new Vector2(v[0], v.Length > 1 ? v[1] : v[0])
            : f.FieldType == typeof(int) ? (int)v[0] : f.FieldType == typeof(bool) ? v[0] != 0 : v[0];
        f.SetValue(null, value);
        Core.Log($"{w[0]} = {value}");
    }
}
