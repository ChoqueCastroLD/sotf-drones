using Sons.Items.Core;
using TheForest.Utils;
using UnityEngine;

namespace Drones;

public class Data
{
    public List<Saved> Drones = new();
    // The game forgets the controller if it was in the hands when saved: kept here too.
    public int Ctrl;
    public bool Held;
    // The drones and controllers already taken from where Endnight left them (host only).
    public List<string> Taken = new();
}

public class Saved
{
    public float X, Y, Z, Yaw, Battery = 1;
    public int Load, Count;
    public float Hp = 1;
    public bool Wet, Broken;
}

// Every drone in the world: launched, flown, picked up, saved.
public static class Fleet
{
    public static readonly List<Drone> All = new();
    public static Data Saved;
    static readonly Dictionary<int, float> _orphan = new();
    static Transform _prompt;
    static Drone _focus;
    static int _act;
    const int ActPick = 1, ActAttach = 2, ActBattery = 3, ActRepair = 4, ActSalvage = 5, ActProp = 6;
    public const int Tape = 419, Board = 416, Wire = 418;
    public static float Reach = 3.2f;

    public static Drone Mine
    {
        get
        {
            // (A wreck is no one's to fly: the controller looks for another drone.)
            foreach (var d in All) if (d.Owner == Net.Me && d.Owner != 0 && !d.Gone && !d.Broken) return d;
            return null;
        }
    }

    public static Drone Find(int id)
    {
        foreach (var d in All) if (d.Id == id) return d;
        return null;
    }

    public static void Open()
    {
        if (Saved == null) return;
        var inv = LocalPlayer.Inventory;
        if (Saved.Ctrl > 0 && inv && inv.AmountOf(Items.CtrlId) <= 0)
        {
            inv.AddItem(Items.CtrlId, 1, true, false, null);
            if (Saved.Held) inv.TryEquip(Items.CtrlId, false, false, false);
        }
        if (Net.Client) { Saved = null; return; }
        Props.Load(Saved.Taken);
        foreach (var s in Saved.Drones)
        {
            var d = new Drone { Id = NewId(), Owner = 0, Pos = new Vector3(s.X, s.Y, s.Z), Yaw = s.Yaw, Battery = s.Battery, Load = s.Load, Count = s.Count, Open = 0,
                Hp = s.Hp <= 0 && !s.Broken ? 1 : s.Hp, Wet = s.Wet };
            if (s.Broken) { d.Mode = Mode.Broken; d.Hp = 0; d.Open = 1; }
            Add(d);
        }
        Saved = null;
    }

    public static void Close()
    {
        foreach (var d in All) d.Destroy();
        All.Clear();
        _orphan.Clear();
        if (_prompt) UnityEngine.Object.Destroy(_prompt.gameObject);
        _prompt = null;
        _focus = null;
        Ai.Close();
    }

    public static void Add(Drone d)
    {
        if (Find(d.Id) != null) return;
        All.Add(d);
        d.Build();
        Net.Spawn(d);
    }

    public static int NewId()
    {
        int id;
        do id = Guid.NewGuid().GetHashCode() & int.MaxValue; while (id == 0 || Find(id) != null);
        return id;
    }

    public static Data Save()
    {
        var inv = LocalPlayer.Inventory;
        var data = new Data { Ctrl = inv ? inv.AmountOf(Items.CtrlId) : 0, Held = Items.Holding };
        if (!Net.Client) data.Taken = Props.Taken.ToList();
        // (A guest keeps only their controller: the drones are the host's world.)
        foreach (var d in All)
        {
            if (d.Gone || Net.Client) continue;
            data.Drones.Add(new Saved { X = d.Pos.x, Y = d.Flying ? d.Floor : d.Pos.y, Z = d.Pos.z, Yaw = d.Yaw, Battery = d.Battery, Load = d.Load, Count = d.Count,
                Hp = d.Hp, Wet = d.Wet, Broken = d.Broken });
        }
        // Drones still in the air, or in someone's hands, land where they are.
        return data;
    }

    public static void Load(Data data) => Saved = data;

    public static void Tick()
    {
        var dt = Time.deltaTime;
        if (dt <= 0) return;
        for (var i = All.Count - 1; i >= 0; i--)
        {
            var d = All[i];
            if (!d.Root) d.Build();
            if (d.Local)
            {
                d.Simulate(dt);
                if (Net.Online && d.Due(d.Spinning > 0 || d.Packing || d.Tossing ? 12 : 1)) Net.Pose(d);
            }
            else d.Follow(dt);
            if (Core.Host && d.Owner != 0 && d.Owner != Net.Me) Orphan(d);
        }
        Ai.Tick();
    }

    // Its pilot left the game: the drone lands on its own and waits.
    static void Orphan(Drone d)
    {
        if (Core.PlayerById(d.Owner)) { _orphan.Remove(d.Id); return; }
        if (!_orphan.TryGetValue(d.Id, out var since)) { _orphan[d.Id] = Time.time; return; }
        if (Time.time - since < 4) return;
        _orphan.Remove(d.Id);
        d.Owner = 0;
        d.Packing = false;
        if (d.Flying) d.Mode = Mode.Land;
    }

    public static void Late()
    {
        foreach (var d in All) d.Pose();
        Focus();
    }

    public static void Remove(Drone d)
    {
        d.Destroy();
        All.Remove(d);
        if (Pilot.Fpv == d) Pilot.Exit(false);
    }

    // ---------------------------------------------------------------- launching from the hands

    public static bool CanLaunch => Mine == null && LocalPlayer.Inventory && LocalPlayer.Inventory.AmountOf(Items.DroneId) > 0;

    public static void Launch()
    {
        if (!CanLaunch) return;
        var cam = Camera.main ? Camera.main.transform : LocalPlayer.Transform;
        var me = LocalPlayer.Transform;
        var flat = Core.Flat(cam.forward).normalized;
        if (flat.sqrMagnitude < 0.01f) flat = me.forward;
        // Set down a step ahead, on whatever is there (a rock, a floor), else the ground.
        var spot = me.position + flat * 1.6f;
        var hand = cam.position + flat * 0.45f + Vector3.down * 0.35f;
        var ground = Physics.Raycast(spot + Vector3.up * 2, Vector3.down, out var hit, 6, Core.Solid, QueryTriggerInteraction.Ignore) ? hit.point : new Vector3(spot.x, Core.TerrainY(spot), spot.z);
        LocalPlayer.Inventory.RemoveItem(Items.DroneId, 1, false, false, false, null, false);
        var d = new Drone { Id = NewId(), Owner = Net.Me, Pos = hand, Yaw = Quaternion.LookRotation(flat).eulerAngles.y, Open = 0 };
        d.Toss(hand, ground);
        Add(d);
        Fx.Click(hand, 0.9f);
    }

    // ---------------------------------------------------------------- looking at a drone

    static void Focus()
    {
        _focus = null;
        _act = 0;
        string text = null;
        var icon = 0;
        Texture tex = null;
        Props.Prop prop = null;
        if (LocalPlayer.IsInWorld && Pilot.Fpv == null && Camera.main && (All.Count > 0 || Props.All.Count > 0))
        {
            var cam = Camera.main.transform;
            var best = 0.45f;
            foreach (var d in All)
            {
                if (d.Gone || d.Packing || d.Tossing) continue;
                var to = d.Center3 - cam.position;
                var along = Vector3.Dot(to, cam.forward);
                if (along < 0.2f || along > Reach) continue;
                var off = (to - cam.forward * along).magnitude;
                if (off < best) { best = off; _focus = d; }
            }
            prop = Props.Looked(cam, Reach, ref best);
            if (prop != null) _focus = null;
        }
        var f = _focus;
        if (prop != null)
        {
            _act = ActProp;
            tex = Assets.Tex(prop.Item == Items.CtrlId ? "controller" : "drone");
            text = Lang.T(Lang.PickUp);
        }
        else if (f != null)
        {
            var held = LocalPlayer.Inventory.RightHandItem?._itemID ?? 0;
            var inv = LocalPlayer.Inventory;
            var mineOrFree = f.Owner == Net.Me || f.Owner == 0 || !f.Flying;
            // A wreck that has dried out can be taped back together; one drowned or past saving only gives its parts.
            var hurt = f.Broken || (!f.Flying && f.Hp < 0.99f);
            if (hurt && mineOrFree && inv.AmountOf(Tape) > 0 && !(f.Broken && f.UnderWater))
            {
                _act = ActRepair;
                icon = Tape;
                text = $"{Lang.T(Lang.Repair)} ({Mathf.RoundToInt(f.Hp * 100)}%)";
            }
            else if (f.Broken && mineOrFree)
            {
                _act = ActSalvage;
                icon = Board;
                text = Lang.T(Lang.Salvage);
            }
            else if (f.Broken) { }
            else if (Payload.Kinds.ContainsKey(held) && (f.Load == 0 || f.Load == held) && f.Count < Payload.Max)
            {
                _act = ActAttach;
                icon = held;
                text = $"{Lang.T(Lang.Attach)} {Name(held)} ({f.Count + 1}/{Payload.Max})";
            }
            else if (mineOrFree && !f.Flying && f.Battery < 0.6f && inv.AmountOf(Items.Batteries) > 0)
            {
                _act = ActBattery;
                icon = Items.Batteries;
                text = $"{Lang.T(Lang.Battery)} ({Mathf.RoundToInt(f.Battery * 100)}%)";
            }
            else if (mineOrFree && (Mine == null || Mine == f))
            {
                _act = ActPick;
                tex = Assets.Tex("drone");
                text = Lang.T(Lang.PickUp);
            }
        }
        Fx.Prompt(ref _prompt, prop != null ? prop.At + Vector3.up * 0.25f : f != null ? f.Center3 + Vector3.up * 0.25f : Vector3.zero, icon, tex, text);
        if (_act == 0 || !Sons.Input.InputSystem.InputMapping.@default.Take.WasPerformedThisFrame()) return;
        switch (_act)
        {
            case ActAttach: Payload.Attach(f, LocalPlayer.Inventory.RightHandItem._itemID); break;
            case ActPick: Net.PickAsk(f); break;
            case ActProp: Net.PropAsk(prop.Key); break;
            // (Two players at once: the host gives it to the first, so nothing is paid or taken twice.)
            case ActBattery:
            case ActRepair:
            case ActSalvage: Net.UseAsk(f, _act); break;
        }
    }

    // Host: is it still a wreck, still hurt, still on a flat battery? Else someone was quicker.
    // Attaching carries the item in the act: ActAttach in the low bits, the item id above them.
    public static int AttachAct(int item) => ActAttach | item << 4;

    public static bool Needs(Drone d, int act) => (act & 15) switch
    {
        ActAttach => !d.Broken && Payload.Kinds.ContainsKey(act >> 4) && (d.Load == 0 || d.Load == act >> 4) && d.Count < Payload.Max,
        ActSalvage => d.Broken,
        ActRepair => d.Broken || (!d.Flying && d.Hp < 0.99f),
        ActBattery => !d.Broken && !d.Flying && d.Battery < 0.6f,
        _ => false,
    };

    // The host said it is ours: pay the tape or battery, or take the parts.
    public static void Used(int act, int load, int count, Vector3 at)
    {
        var inv = LocalPlayer.Inventory;
        if (!inv) return;
        switch (act & 15)
        {
            case ActAttach:
                inv.RemoveItem(act >> 4, 1, false, false, false, null, false);
                Fx.Click(at, 0.8f);
                break;
            case ActBattery:
                inv.RemoveItem(Items.Batteries, 1, false, false, false, null, false);
                Fx.Click(at, 1.3f);
                break;
            case ActRepair:
                inv.RemoveItem(Tape, 1, false, false, false, null, false);
                Fx.Click(at, 1.1f);
                break;
            case ActSalvage:
                inv.AddItem(Board, 1, true, false, null);
                inv.AddItem(Wire, 1, true, false, null);
                if (load != 0 && count > 0) inv.AddItem(load, count, true, false, null);
                Fx.Click(at, 0.7f);
                break;
        }
    }

    // Host: what it does to the drone, on every machine.
    public static void Apply(Drone d, int act)
    {
        switch (act & 15)
        {
            case ActAttach: Net.State(d, act >> 4, d.Count + 1, d.Battery); break;
            case ActBattery: Net.State(d, d.Load, d.Count, 1); break;
            case ActRepair: Net.Fix(d); break;
            case ActSalvage: Net.Remove(d); break;
        }
    }

    static string Name(int id)
    {
        var ui = ItemDatabaseManager.ItemById(id)?._uiData;
        if (ui == null) return "";
        try { var t = ui.GetTitleLocalized(); if (!string.IsNullOrEmpty(t)) return t; } catch { }
        return ui._title;
    }

    // The host said who takes it: they own it now and fold it into their hands.
    public static void Picked(Drone d, ulong who)
    {
        d.Owner = who;
        d.Packing = true;
        if (d.Flying) d.Mode = Mode.Landed;
        if (Pilot.Fpv == d && who != Net.Me) Pilot.Exit(false);
        if (who != Net.Me) return;
        d.Packed = () => d.Grab(() =>
        {
            var inv = LocalPlayer.Inventory;
            if (inv)
            {
                inv.AddItem(Items.DroneId, 1, true, false, null);
                if (d.Load != 0 && d.Count > 0) inv.AddItem(d.Load, d.Count, true, false, null);
            }
            Net.Remove(d);
        });
    }

    public static string Status()
    {
        if (All.Count == 0) return "no drones";
        return string.Join("; ", All.Select(d => $"#{d.Id} owner={d.Owner} {d.Mode} pos={d.Pos:F1} alt={d.Altitude:F1} bat={d.Battery:P0} load={d.Load}x{d.Count} open={d.Open:F2} spin={d.Spinning:F2} hp={d.Hp:P0} wet={d.Wet} local={d.Local}"));
    }
}
