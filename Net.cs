using Bolt;
using SonsSdk.Networking;
using TheForest.Utils;
using UdpKit;
using UnityEngine;

namespace Drones;

// Whoever flies a drone owns where it is and sends it; the host passes everything on and decides who picks one up.
// Alone, none of this is sent.
public class Net : Packets.NetEvent
{
    const byte HelloMsg = 1, SpawnMsg = 2, PoseMsg = 3, StateMsg = 4, PickAskMsg = 5, PickedMsg = 6, RemoveMsg = 7, DropMsg = 8, ClaimAskMsg = 9,
        HurtMsg = 10, FixMsg = 11, BoomMsg = 12, StrikeMsg = 13, UseAskMsg = 14, UsedMsg = 15, PropAskMsg = 16, PropMsg = 17;

    public static readonly Net Event = new();
    public override string Id => "Drones_Net";

    public static bool Online => BoltNetwork.isRunning;
    public static bool Client => BoltNetwork.isClient;
    // Looked up once a frame: it is read many times each frame.
    static int _meAt = -1;
    static ulong _me;
    public static ulong Me
    {
        get
        {
            if (_meAt == Time.frameCount) return _me;
            _meAt = Time.frameCount;
            // (A dedicated server plays no one: it owns nothing and only passes things on.)
            if (Core.Ds) return _me = 0;
            return _me = Online && LocalPlayer.Transform && LocalPlayer.Transform.GetComponent<BoltEntity>() is { } e && e.isAttached ? e.networkId.PackedValue : 1;
        }
    }

    public static ulong IdOf(Component c) => c && c.GetComponent<BoltEntity>() is { } e && e.isAttached ? e.networkId.PackedValue : 0;

    static GlobalTargets Out => Client ? GlobalTargets.OnlyServer : GlobalTargets.Others;

    static void V3(UdpPacket p, Vector3 v) { p.WriteFloat(v.x); p.WriteFloat(v.y); p.WriteFloat(v.z); }
    static Vector3 V3(UdpPacket p) => new(p.ReadFloat(), p.ReadFloat(), p.ReadFloat());

    public static void Hello()
    {
        if (!Client) return;
        var p = Event.NewPacket(1, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(HelloMsg);
        Event.Send(p);
    }

    public static void Spawn(Drone d, GlobalTargets? to = null)
    {
        if (!Online) return;
        var p = Event.NewPacket(64, to ?? Out);
        p.Packet.WriteByte(SpawnMsg);
        WriteSpawn(p.Packet, d);
        Event.Send(p);
    }

    static void WriteSpawn(UdpPacket p, Drone d)
    {
        p.WriteInt(d.Id);
        p.WriteULong(d.Owner);
        V3(p, d.Pos);
        p.WriteFloat(d.Yaw);
        p.WriteFloat(d.Battery);
        p.WriteInt(d.Load);
        p.WriteInt(d.Count);
        p.WriteFloat(d.Open);
        p.WriteByte((byte)d.Mode);
        p.WriteFloat(d.Hp);
        p.WriteBool(d.Wet);
    }

    public static void Pose(Drone d)
    {
        if (!Online) return;
        var p = Event.NewPacket(64, Out);
        p.Packet.WriteByte(PoseMsg);
        WritePose(p.Packet, d.Id, d.Pos, d.Vel, d.Yaw, d.Cam, d.Mode, d.Spinning, d.Open, d.Battery, d.Hp, d.Wet);
        Event.Send(p);
    }

    static void WritePose(UdpPacket p, int id, Vector3 pos, Vector3 vel, float yaw, float cam, Mode mode, float spin, float open, float battery, float hp, bool wet)
    {
        p.WriteInt(id);
        V3(p, pos);
        V3(p, vel);
        p.WriteFloat(yaw);
        p.WriteFloat(cam);
        p.WriteByte((byte)mode);
        p.WriteFloat(spin);
        p.WriteFloat(open);
        p.WriteFloat(battery);
        p.WriteFloat(hp);
        p.WriteBool(wet);
    }

    // What hangs under it and how full its battery is. Felt here at once; everyone else hears it.
    public static void State(Drone d, int load, int count, float battery)
    {
        d.Load = count > 0 ? load : 0;
        d.Count = count;
        d.Battery = battery;
        if (!Online) return;
        var p = Event.NewPacket(20, Out);
        p.Packet.WriteByte(StateMsg);
        p.Packet.WriteInt(d.Id);
        p.Packet.WriteInt(d.Load);
        p.Packet.WriteInt(d.Count);
        p.Packet.WriteFloat(d.Battery);
        Event.Send(p);
    }

    public static void PickAsk(Drone d)
    {
        if (!Client) { Picked(d, Me); return; }
        var p = Event.NewPacket(8, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(PickAskMsg);
        p.Packet.WriteInt(d.Id);
        Event.Send(p);
    }

    // One of the drones or controllers lying on the island: the host gives it to the first to ask.
    public static void PropAsk(string key)
    {
        if (!Client) { PropTake(key, Me); return; }
        var p = Event.NewPacket(64, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(PropAskMsg);
        p.Packet.WriteString(key);
        Event.Send(p);
    }

    static void PropTake(string key, ulong who)
    {
        if (string.IsNullOrEmpty(key) || !Props.Take(key)) return;
        if (who == Me && who != 0) Props.Gone(key, true);
        PropSend(key, who);
    }

    static void PropSend(string key, ulong who)
    {
        if (!Online) return;
        var p = Event.NewPacket(80, GlobalTargets.Others);
        p.Packet.WriteByte(PropMsg);
        p.Packet.WriteString(key);
        p.Packet.WriteULong(who);
        Event.Send(p);
    }

    // Taking the sticks of a drone nobody flies.
    public static void ClaimAsk(Drone d)
    {
        if (!Client) { Own(d, Me, false); return; }
        var p = Event.NewPacket(8, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(ClaimAskMsg);
        p.Packet.WriteInt(d.Id);
        Event.Send(p);
    }

    // Host: the first to ask gets it.
    static void Picked(Drone d, ulong who)
    {
        if (d == null || d.Packing || d.Gone) return;
        if (d.Owner != 0 && d.Owner != who && Core.PlayerById(d.Owner) && d.Flying) return;
        Own(d, who, true);
    }

    // Stripping a wreck, taping it or a fresh battery: the host lets only the first to ask do it.
    public static void UseAsk(Drone d, int act)
    {
        if (!Client) { Use(d, act, Me); return; }
        var p = Event.NewPacket(12, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(UseAskMsg);
        p.Packet.WriteInt(d.Id);
        p.Packet.WriteInt(act);
        Event.Send(p);
    }

    // Host: still needed, so it is theirs. Only they pay or get the parts; everyone sees the drone change.
    static void Use(Drone d, int act, ulong who)
    {
        if (d == null || d.Gone || d.Packing || who == 0 || !Fleet.Needs(d, act)) return;
        int load = d.Load, count = d.Count;
        var at = d.Center3;
        if (who == Me) Fleet.Used(act, load, count, at);
        else if (Online)
        {
            var p = Event.NewPacket(40, GlobalTargets.Others);
            p.Packet.WriteByte(UsedMsg);
            p.Packet.WriteULong(who);
            p.Packet.WriteInt(act);
            p.Packet.WriteInt(load);
            p.Packet.WriteInt(count);
            V3(p.Packet, at);
            Event.Send(p);
        }
        Fleet.Apply(d, act);
    }

    static void Own(Drone d, ulong who, bool pack)
    {
        if (d == null || d.Gone) return;
        if (!pack && d.Owner != 0 && d.Owner != who && Core.PlayerById(d.Owner)) return;
        if (pack) Fleet.Picked(d, who);
        else d.Owner = who;
        if (!Online) return;
        var p = Event.NewPacket(16, GlobalTargets.Others);
        p.Packet.WriteByte(PickedMsg);
        p.Packet.WriteInt(d.Id);
        p.Packet.WriteULong(who);
        p.Packet.WriteBool(pack);
        Event.Send(p);
    }

    public static void Remove(Drone d)
    {
        d.Gone = true;
        Fleet.Remove(d);
        if (!Online) return;
        var p = Event.NewPacket(8, Out);
        p.Packet.WriteByte(RemoveMsg);
        p.Packet.WriteInt(d.Id);
        Event.Send(p);
    }

    // Something let go from under a drone: everyone sees it fall; the one who dropped it makes it go off.
    public static void Drop(int item, Vector3 at, Vector3 vel, float yaw)
    {
        if (!Online) return;
        var p = Event.NewPacket(44, Out);
        p.Packet.WriteByte(DropMsg);
        p.Packet.WriteULong(Me);
        p.Packet.WriteInt(item);
        V3(p.Packet, at);
        V3(p.Packet, vel);
        p.Packet.WriteFloat(yaw);
        Event.Send(p);
    }

    // Hit by something: whoever flies it takes the damage (shots land on every copy, so this goes to the owner).
    public static void Hurt(Drone d, float amount, bool blast)
    {
        if (d == null || d.Gone) return;
        if (d.Local) { d.Hurt(amount, blast); return; }
        if (!Online) return;
        SendHurt(d.Id, amount, blast);
    }

    static void SendHurt(int id, float amount, bool blast)
    {
        var p = Event.NewPacket(16, Out);
        p.Packet.WriteByte(HurtMsg);
        p.Packet.WriteInt(id);
        p.Packet.WriteFloat(amount);
        p.Packet.WriteBool(blast);
        Event.Send(p);
    }

    // Taped back together: whole, dry, on the ground, on every machine.
    public static void Fix(Drone d)
    {
        if (d == null || d.Gone) return;
        d.Repaired();
        if (!Online) return;
        var p = Event.NewPacket(8, Out);
        p.Packet.WriteByte(FixMsg);
        p.Packet.WriteInt(d.Id);
        Event.Send(p);
    }

    // A drone blowing up: everyone sees and hears it; only here does it hurt.
    public static void Boom(Vector3 at)
    {
        Fx.Blast(at, true);
        if (!Online) return;
        var p = Event.NewPacket(16, Out);
        p.Packet.WriteByte(BoomMsg);
        V3(p.Packet, at);
        Event.Send(p);
    }

    // Flown into a creature: the host, who runs the creatures, hurts it.
    public static void Strike(Sons.Ai.Vail.VailActor actor, float damage)
    {
        if (!actor || damage <= 0) return;
        if (!Client) { Wound(actor, damage); return; }
        var p = Event.NewPacket(20, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(StrikeMsg);
        V3(p.Packet, actor.transform.position);
        p.Packet.WriteFloat(damage);
        Event.Send(p);
    }

    static void Wound(Sons.Ai.Vail.VailActor actor, float damage)
    {
        try { if (actor && !actor.IsDead()) actor.DamageActor(damage, false); }
        catch (Exception e) { Core.Err(e); }
    }

    static Sons.Ai.Vail.VailActor ActorNear(Vector3 at, float within)
    {
        Sons.Ai.Vail.VailActor best = null;
        var bd = within * within;
        try
        {
            foreach (var a in Sons.Ai.Vail.VailActorManager.GetActiveActors())
            {
                if (!a) continue;
                var s = (a.transform.position - at).sqrMagnitude;
                if (s < bd) { bd = s; best = a; }
            }
        }
        catch (Exception e) { Core.Err(e); }
        return best;
    }

    static ulong PlayerOf(BoltConnection c)
    {
        if (c == null || !PlayerTracker.Instance) return 0;
        foreach (var p in PlayerTracker.Instance.AllPlayers)
            if (p && p.GetComponent<BoltEntity>() is { } e && e.isAttached && (e.source?.ConnectionId == c.ConnectionId || e.controller?.ConnectionId == c.ConnectionId))
                return e.networkId.PackedValue;
        return 0;
    }

    public override void Read(UdpPacket packet, BoltConnection from)
    {
        if (!Core.InGame) return;
        try { Handle(packet, from); }
        catch (Exception e) { Core.Err(e); }
    }

    static void Handle(UdpPacket packet, BoltConnection from)
    {
        switch (packet.ReadByte())
        {
            case HelloMsg when !Client:
                foreach (var d in Fleet.All) if (!d.Gone) Spawn(d, GlobalTargets.Others);
                foreach (var k in Props.Taken) PropSend(k, 0);
                break;
            case PropAskMsg when !Client:
            {
                var key = packet.ReadString();
                var who = PlayerOf(from);
                if (who != 0) PropTake(key, who);
                break;
            }
            case PropMsg when Client:
            {
                var key = packet.ReadString();
                var who = packet.ReadULong();
                Props.Gone(key, who == Me && who != 0);
                break;
            }
            case SpawnMsg:
            {
                var d = new Drone { Id = packet.ReadInt(), Owner = packet.ReadULong(), Pos = V3(packet), Yaw = packet.ReadFloat(), Battery = packet.ReadFloat(), Load = packet.ReadInt(), Count = packet.ReadInt(), Open = packet.ReadFloat(), Mode = (Mode)packet.ReadByte(), Hp = packet.ReadFloat(), Wet = packet.ReadBool() };
                if (Fleet.Find(d.Id) is { } known)
                {
                    if (!known.Local) { known.Load = d.Load; known.Count = d.Count; }
                    break;
                }
                d.Heard(d.Pos, Vector3.zero, d.Yaw, d.Cam, d.Mode, d.Mode is Mode.Landed or Mode.Broken ? 0 : 1, d.Open, d.Battery, d.Hp, d.Wet);
                Fleet.All.Add(d);
                d.Build();
                if (!Client) Spawn(d, GlobalTargets.Others);
                break;
            }
            case PoseMsg:
            {
                var id = packet.ReadInt();
                var pos = V3(packet);
                var vel = V3(packet);
                float yaw = packet.ReadFloat(), cam = packet.ReadFloat();
                var mode = (Mode)packet.ReadByte();
                float spin = packet.ReadFloat(), open = packet.ReadFloat(), battery = packet.ReadFloat();
                var hp = packet.ReadFloat();
                var wet = packet.ReadBool();
                var d = Fleet.Find(id);
                if (d == null || d.Local) break;
                d.Heard(pos, vel, yaw, cam, mode, spin, open, battery, hp, wet);
                if (!Client)
                {
                    var p = Event.NewPacket(64, GlobalTargets.Others);
                    p.Packet.WriteByte(PoseMsg);
                    WritePose(p.Packet, id, pos, vel, yaw, cam, mode, spin, open, battery, hp, wet);
                    Event.Send(p);
                }
                break;
            }
            case StateMsg:
            {
                var d = Fleet.Find(packet.ReadInt());
                int load = packet.ReadInt(), count = packet.ReadInt();
                var battery = Mathf.Clamp01(packet.ReadFloat());
                if (d == null) break;
                if (Client) { d.Load = load; d.Count = count; d.Battery = battery; }
                else State(d, load, count, battery);
                break;
            }
            case PickAskMsg when !Client:
                Picked(Fleet.Find(packet.ReadInt()), PlayerOf(from));
                break;
            case UseAskMsg when !Client:
            {
                var d = Fleet.Find(packet.ReadInt());
                Use(d, packet.ReadInt(), PlayerOf(from));
                break;
            }
            case UsedMsg when Client:
            {
                var who = packet.ReadULong();
                int act = packet.ReadInt(), load = packet.ReadInt(), count = packet.ReadInt();
                var at = V3(packet);
                if (who == Me) Fleet.Used(act, load, count, at);
                break;
            }
            case ClaimAskMsg when !Client:
                Own(Fleet.Find(packet.ReadInt()), PlayerOf(from), false);
                break;
            case PickedMsg when Client:
            {
                var d = Fleet.Find(packet.ReadInt());
                var who = packet.ReadULong();
                var pack = packet.ReadBool();
                if (d == null) break;
                if (pack) Fleet.Picked(d, who);
                else d.Owner = who;
                break;
            }
            case RemoveMsg:
            {
                var id = packet.ReadInt();
                var d = Fleet.Find(id);
                if (d != null) { d.Gone = true; Fleet.Remove(d); }
                if (!Client)
                {
                    var p = Event.NewPacket(8, GlobalTargets.Others);
                    p.Packet.WriteByte(RemoveMsg);
                    p.Packet.WriteInt(id);
                    Event.Send(p);
                }
                break;
            }
            case HurtMsg:
            {
                var id = packet.ReadInt();
                var amount = packet.ReadFloat();
                var blast = packet.ReadBool();
                var d = Fleet.Find(id);
                if (d == null) break;
                if (d.Local) d.Hurt(amount, blast);
                else if (!Client) SendHurt(id, amount, blast);
                break;
            }
            case FixMsg:
            {
                var id = packet.ReadInt();
                var d = Fleet.Find(id);
                if (d != null) d.Repaired();
                if (!Client)
                {
                    var p = Event.NewPacket(8, GlobalTargets.Others);
                    p.Packet.WriteByte(FixMsg);
                    p.Packet.WriteInt(id);
                    Event.Send(p);
                }
                break;
            }
            case BoomMsg:
            {
                var at = V3(packet);
                if (!Core.Ds) Fx.Blast(at, false);
                if (!Client)
                {
                    var p = Event.NewPacket(16, GlobalTargets.Others);
                    p.Packet.WriteByte(BoomMsg);
                    V3(p.Packet, at);
                    Event.Send(p);
                }
                break;
            }
            case StrikeMsg when !Client:
            {
                var at = V3(packet);
                var dmg = Mathf.Min(packet.ReadFloat(), 200);
                if (ActorNear(at, 2.5f) is { } a) Wound(a, dmg);
                break;
            }
            case DropMsg:
            {
                var who = packet.ReadULong();
                var item = packet.ReadInt();
                var at = V3(packet);
                var vel = V3(packet);
                var yaw = packet.ReadFloat();
                // (The host passes it to every client, the one who dropped it too: they already see theirs.)
                if (who != Me && !Core.Ds) Payload.Fall(item, at, vel, yaw, false);
                if (!Client)
                {
                    var p = Event.NewPacket(44, GlobalTargets.Others);
                    p.Packet.WriteByte(DropMsg);
                    p.Packet.WriteULong(who);
                    p.Packet.WriteInt(item);
                    V3(p.Packet, at);
                    V3(p.Packet, vel);
                    p.Packet.WriteFloat(yaw);
                    Event.Send(p);
                }
                break;
            }
        }
    }
}
