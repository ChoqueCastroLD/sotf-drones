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
    const byte HelloMsg = 1, SpawnMsg = 2, PoseMsg = 3, StateMsg = 4, PickAskMsg = 5, PickedMsg = 6, RemoveMsg = 7, DropMsg = 8, ClaimAskMsg = 9;

    public static readonly Net Event = new();
    public override string Id => "Drones_Net";

    public static bool Online => BoltNetwork.isRunning;
    public static bool Client => BoltNetwork.isClient;
    public static ulong Me => Online && LocalPlayer.Transform && LocalPlayer.Transform.GetComponent<BoltEntity>() is { } e && e.isAttached ? e.networkId.PackedValue : 1;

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
    }

    public static void Pose(Drone d)
    {
        if (!Online) return;
        var p = Event.NewPacket(64, Out);
        p.Packet.WriteByte(PoseMsg);
        WritePose(p.Packet, d.Id, d.Pos, d.Vel, d.Yaw, d.Cam, d.Mode, d.Spinning, d.Open, d.Battery, d.Recording);
        Event.Send(p);
    }

    static void WritePose(UdpPacket p, int id, Vector3 pos, Vector3 vel, float yaw, float cam, Mode mode, float spin, float open, float battery, bool rec)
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
        p.WriteBool(rec);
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
                break;
            case SpawnMsg:
            {
                var d = new Drone { Id = packet.ReadInt(), Owner = packet.ReadULong(), Pos = V3(packet), Yaw = packet.ReadFloat(), Battery = packet.ReadFloat(), Load = packet.ReadInt(), Count = packet.ReadInt(), Open = packet.ReadFloat(), Mode = (Mode)packet.ReadByte() };
                if (Fleet.Find(d.Id) is { } known)
                {
                    if (!known.Local) { known.Load = d.Load; known.Count = d.Count; }
                    break;
                }
                d.Heard(d.Pos, Vector3.zero, d.Yaw, d.Cam, d.Mode, d.Mode == Mode.Landed ? 0 : 1, d.Open, d.Battery);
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
                var rec = packet.ReadBool();
                var d = Fleet.Find(id);
                if (d == null || d.Local) break;
                d.Heard(pos, vel, yaw, cam, mode, spin, open, battery);
                d.Recording = rec;
                if (!Client)
                {
                    var p = Event.NewPacket(64, GlobalTargets.Others);
                    p.Packet.WriteByte(PoseMsg);
                    WritePose(p.Packet, id, pos, vel, yaw, cam, mode, spin, open, battery, rec);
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
            case DropMsg:
            {
                var who = packet.ReadULong();
                var item = packet.ReadInt();
                var at = V3(packet);
                var vel = V3(packet);
                var yaw = packet.ReadFloat();
                // (The host passes it to every client, the one who dropped it too: they already see theirs.)
                if (who != Me) Payload.Fall(item, at, vel, yaw, false);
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
