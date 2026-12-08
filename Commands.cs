using SonsSdk;
using TheForest.Utils;
using UnityEngine;

namespace Drones;

// Console commands (F1) for testing, and to get a lost or stuck drone back. They act on your drone, else the nearest one.
public static class Commands
{
    public static bool Infinite;

    static void Say(string text)
    {
        Core.Log(text);
        try { SonsTools.ShowMessage(text, 3); } catch { }
    }

    static Drone Pick()
    {
        if (!Core.InGame) { Say("Not in a game"); return null; }
        var d = Fleet.Mine ?? Pilot.Target;
        if (d == null && LocalPlayer.Transform)
        {
            var best = float.MaxValue;
            foreach (var x in Fleet.All)
            {
                if (x.Gone || x.Packing) continue;
                var s = (x.Pos - LocalPlayer.Transform.position).sqrMagnitude;
                if (s < best) { best = s; d = x; }
            }
        }
        if (d == null) { Say("No drone out"); return null; }
        if (!d.Local)
        {
            Net.ClaimAsk(d);
            Say("That drone is someone else's: try again once they let it go");
            return null;
        }
        return d;
    }

    static void Mode(Drone d, Mode m, string what)
    {
        if (Pilot.Fpv == d) Pilot.Exit(false);
        d.SetMode(m);
        Say(what);
    }
    public static void Help(string _) => Say("drones_give, drones_status, drones_recall, drones_here, drones_mode <name>, drones_land, drones_charge, drones_fix, drones_hurt [amount|boom], " +
                                      "drones_arm <grenade|molotov|bomb> [1-3], drones_pickup, drones_infinite, drones_clear, drones_tune");
    public static void Give(string _)
    {
        Items.Give();
        Say("Drone, controller, payloads and batteries added");
    }
    public static void Status(string _) => Say(Fleet.Status());

    // Back to you and down at your feet.
    public static void Recall(string _)
    {
        if (Pick() is { } d) Mode(d, global::Drones.Mode.Return, "Drone coming back");
    }

    // Stuck in a tree, lost in the dark: put it in front of you, hovering.
    public static void Here(string _)
    {
        if (Pick() is not { } d || !LocalPlayer.Transform) return;
        if (Pilot.Fpv == d) Pilot.Exit(false);
        var me = LocalPlayer.Transform;
        d.Pos = me.position + me.forward * 2.5f + Vector3.up * 1.5f;
        d.Vel = Vector3.zero;
        d.Open = 1;
        d.SetMode(global::Drones.Mode.Hover);
        Say("Drone in front of you");
    }
    public static void SetMode(string args)
    {
        var name = (args ?? "").Trim().ToLowerInvariant();
        Mode? m = name switch
        {
            "hover" => global::Drones.Mode.Hover, "follow" => global::Drones.Mode.Follow, "orbit" => global::Drones.Mode.Orbit,
            "bird" => global::Drones.Mode.Bird, "return" => global::Drones.Mode.Return,
            "land" => global::Drones.Mode.Land, _ => null,
        };
        if (m == null) { Say("drones_mode hover|follow|orbit|bird|return|land"); return; }
        if (Pick() is not { } d) return;
        if (d.Broken) { Say("The drone is broken: drones_fix"); return; }
        Mode(d, m.Value, "Drone: " + Osd.ModeName(m.Value));
    }
    public static void Land(string _)
    {
        if (Pick() is { } d) Mode(d, global::Drones.Mode.Land, "Drone landing");
    }
    // Good as new: Hp, water and wreck undone.
    public static void Fix(string _)
    {
        if (Pick() is not { } d) return;
        Net.Fix(d);
        Say("Drone repaired");
    }

    // For testing the damage: drones_hurt [0-1], drones_hurt boom.
    public static void Hurt(string args)
    {
        if (Pick() is not { } d) return;
        var a = (args ?? "").Trim().ToLowerInvariant();
        if (a == "boom") { d.Explode(); Say("Boom"); return; }
        var n = float.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0.34f;
        Net.Hurt(d, n, false);
        Say($"Drone hurt: {Mathf.RoundToInt(d.Hp * 100)}%");
    }
    public static void Charge(string _)
    {
        if (Pick() is not { } d) return;
        Net.State(d, d.Load, d.Count, 1);
        Say("Battery full");
    }

    // Payload without the items, for trying drops.
    public static void Arm(string args)
    {
        var w = (args ?? "").Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var item = w.Length == 0 ? 0 : w[0] switch { "grenade" => Payload.Grenade, "molotov" => Payload.Molotov, "bomb" or "timebomb" => Payload.TimeBomb, _ => 0 };
        if (item == 0) { Say("drones_arm grenade|molotov|bomb [1-3]"); return; }
        var n = w.Length > 1 && int.TryParse(w[1], out var k) ? Mathf.Clamp(k, 1, Payload.Max) : Payload.Max;
        if (Pick() is not { } d) return;
        Net.State(d, item, n, d.Battery);
        Say($"Drone armed: {n}");
    }

    // Folds it back into your backpack from wherever it is.
    public static void Pickup(string _)
    {
        if (Pick() is not { } d) return;
        if (Pilot.Fpv == d) Pilot.Exit(false);
        Net.PickAsk(d);
        Say("Drone packed into your backpack");
    }
    public static void Endless(string _)
    {
        Infinite = !Infinite;
        Say("Infinite battery " + (Infinite ? "on" : "off"));
    }

    // Every drone in the world gone (the host's call): when one is broken beyond saving.
    public static void Clear(string _)
    {
        if (!Core.Host) { Say("Only the host can clear drones"); return; }
        if (Pilot.Fpv != null) Pilot.Exit(false);
        var n = 0;
        foreach (var d in Fleet.All.ToArray())
            if (!d.Gone) { Net.Remove(d); n++; }
        Say($"{n} drone(s) removed");
    }
    public static void Tune(string args) => Tunables.Set(args);
}
