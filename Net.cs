using System.Collections;
using Bolt;
using HarmonyLib;
using RedLoader;
using SonsSdk.Networking;
using TheForest.Utils;
using UdpKit;
using UnityEngine;

namespace Drones;

// Whoever flies a drone owns where it is and sends it; the host passes everything on and decides who picks one up.
// Alone, none of this is sent.
//
// A packet is one raw UDP datagram: it can be lost and is never sent again by itself. So:
// - the hello on joining is sent again every 2 s (5 times at most) until the host's whole answer is in;
// - what hands out or costs items carries an id: a guest's ask is sent again until the host answers it (the host
//   answers a repeat without doing it twice), and the host's "it's yours" is sent again until the guest says it
//   got it (a guest never applies the same id twice);
// - a drone heard of but unknown here is asked for (a few times);
// - removing a drone and taking its sticks are sent twice.
public class Net : Packets.NetEvent
{
    const byte HelloMsg = 1, SpawnMsg = 2, PoseMsg = 3, StateMsg = 4, PickAskMsg = 5, PickedMsg = 6, RemoveMsg = 7, DropMsg = 8, ClaimAskMsg = 9,
        HurtMsg = 10, FixMsg = 11, BoomMsg = 12, StrikeMsg = 13, UseAskMsg = 14, UsedMsg = 15, PropAskMsg = 16, PropMsg = 17,
        AckMsg = 18, AnsMsg = 19, WhoMsg = 20, DoneMsg = 21, EyesMsg = 22;

    const int Hellos = 5, Resends = 8, Burst = 25, MaxIds = 200;
    const float HelloAfter = 2, ResendAfter = 0.5f, AgainAfter = 0.3f;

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

    // The host answering one guest, or a guest talking to the host.
    static Packets.EventPacket To(int size, BoltConnection to) => to != null ? Event.NewPacket(size, to) : Event.NewPacket(size, Out);

    // Forgotten on leaving the world.
    public static void Clear()
    {
        _greeted = true;
        _grants.Clear();
        _asks.Clear();
        _got.Clear();
        _seen.Clear();
        _who.Clear();
        _removed.Clear();
    }

    // ---------------------------------------------------------------- hello

    static int _hellos;
    static bool _greeted = true, _helloLoop;

    // On joining: ask for every drone and taken prop, and ask again until the whole answer is in.
    public static void Hello()
    {
        if (!Client) return;
        _hellos = 0;
        _greeted = false;
        SendHello();
        if (!_helloLoop) HelloLoop().RunCoro();
    }

    static void SendHello()
    {
        _hellos++;
        var p = Event.NewPacket(1, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(HelloMsg);
        Event.Send(p);
    }

    static IEnumerator HelloLoop()
    {
        _helloLoop = true;
        while (Client && Core.InGame && !_greeted)
        {
            yield return new WaitForSeconds(HelloAfter);
            if (_greeted || !Client || !Core.InGame) break;
            if (_hellos >= Hellos) { Core.Log("the host never answered the hello in full"); break; }
            SendHello();
        }
        _helloLoop = false;
    }

    // Host: every drone and taken prop to the one who said hello, a few a frame, then what it all was.
    static IEnumerator Greet(BoltConnection to)
    {
        var drones = Fleet.All.Where(d => !d.Gone).ToList();
        var props = Props.Taken.ToList();
        var n = 0;
        foreach (var d in drones)
        {
            if (!Core.InGame || !Try(() => Spawn(d, to))) yield break;
            if (++n % Burst == 0) yield return null;
        }
        foreach (var k in props)
        {
            if (!Core.InGame || !Try(() => PropSend(k, 0, 0, to))) yield break;
            if (++n % Burst == 0) yield return null;
        }
        yield return null;
        if (!Core.InGame) yield break;
        var ids = drones.Where(d => !d.Gone).Select(d => d.Id).Take(MaxIds).ToList();
        Try(() =>
        {
            var p = Event.NewPacket(9 + ids.Count * 4, to);
            p.Packet.WriteByte(DoneMsg);
            p.Packet.WriteInt(props.Count);
            p.Packet.WriteInt(ids.Count);
            foreach (var id in ids) p.Packet.WriteInt(id);
            Event.Send(p);
        });
    }

    // Guest: the answer is whole when every drone in it and as many taken props are known here.
    static void Done(UdpPacket packet)
    {
        var props = packet.ReadInt();
        var n = Mathf.Min(packet.ReadInt(), MaxIds);
        var missing = 0;
        for (var i = 0; i < n; i++)
        {
            var id = packet.ReadInt();
            if (Fleet.Find(id) == null && !_removed.Contains(id)) missing++;
        }
        if (Props.Taken.Count < props) missing++;
        if (missing == 0) _greeted = true;
        Core.Log(missing == 0 ? $"hello answered: {n} drones, {props} taken props" : $"hello answer incomplete ({missing} missing), asking again");
    }

    static bool Try(Action a)
    {
        try { a(); return true; }
        catch (Exception e) { Core.Err(e); return false; }
    }

    // ---------------------------------------------------------------- sent until answered

    class Retry
    {
        public int Id, Tries;
        public Action Send;
    }

    // Host: "it's yours" not yet acknowledged. Guest: asks not yet answered.
    static readonly List<Retry> _grants = new(), _asks = new();
    // Guest: the grants already applied. Host: the asks already done, by player and id, with when.
    static readonly HashSet<int> _got = new();
    static readonly Dictionary<(ulong, int), float> _seen = new();
    static int _nextId = Guid.NewGuid().GetHashCode() & 0xFFFFFF;
    static bool _resending;

    static int NextId() => ++_nextId == 0 ? ++_nextId : _nextId;

    static void Keep(List<Retry> list, Action<int> send)
    {
        var r = new Retry { Id = NextId() };
        r.Send = () => send(r.Id);
        r.Send();
        list.Add(r);
        if (!_resending) ResendLoop().RunCoro();
    }

    // Runs only while something waits for an answer.
    static IEnumerator ResendLoop()
    {
        _resending = true;
        while (Online && Core.InGame && (_grants.Count > 0 || _asks.Count > 0))
        {
            yield return new WaitForSeconds(ResendAfter);
            Step(_grants, "grant");
            Step(_asks, "ask");
        }
        _grants.Clear();
        _asks.Clear();
        _resending = false;
    }

    static void Step(List<Retry> list, string what)
    {
        for (var i = list.Count - 1; i >= 0; i--)
        {
            var r = list[i];
            if (++r.Tries > Resends) { list.RemoveAt(i); Core.Log($"{what} {r.Id} never answered"); continue; }
            if (!Try(r.Send)) list.RemoveAt(i);
        }
    }

    static bool Kept(int gid) => _grants.Any(g => g.Id == gid);

    static void Done(List<Retry> list, int id)
    {
        for (var i = list.Count - 1; i >= 0; i--) if (list[i].Id == id) list.RemoveAt(i);
    }

    // Guest: a grant to me. Acknowledged every time; true only the first time.
    static bool Fresh(int gid)
    {
        var p = Event.NewPacket(5, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(AckMsg);
        p.Packet.WriteInt(gid);
        Event.Send(p);
        return _got.Add(gid);
    }

    // Host: answer an ask; true when it was already done (sent again because the answer got lost).
    static bool Repeat(ulong who, int rid, BoltConnection from)
    {
        if (from != null)
        {
            var p = Event.NewPacket(5, from);
            p.Packet.WriteByte(AnsMsg);
            p.Packet.WriteInt(rid);
            Event.Send(p);
        }
        if (_seen.ContainsKey((who, rid))) return true;
        if (_seen.Count > 64)
            foreach (var k in _seen.Where(x => Time.time - x.Value > 60).Select(x => x.Key).ToList()) _seen.Remove(k);
        _seen[(who, rid)] = Time.time;
        return false;
    }

    // Idempotent news: sent now and once more a moment later.
    static void Twice(Action send)
    {
        send();
        Again(send).RunCoro();
    }

    static IEnumerator Again(Action send)
    {
        yield return new WaitForSeconds(AgainAfter);
        if (Online && Core.InGame) Try(send);
    }

    // ---------------------------------------------------------------- unknown drones

    // Drones gone for good: never asked for or built again.
    static readonly HashSet<int> _removed = new();
    static readonly Dictionary<int, (int n, float at)> _who = new();

    // Heard of a drone this machine doesn't have (its spawn got lost): ask whoever sent that, now and then, a few times.
    static void Unknown(int id, BoltConnection from)
    {
        if (_removed.Contains(id) || !Client && from == null) return;
        _who.TryGetValue(id, out var w);
        if (w.n >= 5 || Time.time < w.at) return;
        _who[id] = (w.n + 1, Time.time + 1);
        var p = To(5, Client ? null : from);
        p.Packet.WriteByte(WhoMsg);
        p.Packet.WriteInt(id);
        Event.Send(p);
    }

    static void Forget(int id)
    {
        _removed.Add(id);
        _who.Remove(id);
    }

    // ---------------------------------------------------------------- messages

    public static void Spawn(Drone d, BoltConnection to = null)
    {
        if (!Online) return;
        var p = To(64, to);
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
        WritePose(p.Packet, d.Id, d.Pos, d.NetVel, d.Yaw, d.Cam, d.Mode, d.Spinning, d.Open, d.Battery, d.Hp, d.Wet);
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
        if (!Client) { Picked(d, Me, null); return; }
        var id = d.Id;
        Keep(_asks, rid =>
        {
            var p = Event.NewPacket(12, GlobalTargets.OnlyServer);
            p.Packet.WriteByte(PickAskMsg);
            p.Packet.WriteInt(rid);
            p.Packet.WriteInt(id);
            Event.Send(p);
        });
    }

    // One of the drones or controllers lying on the island: the host gives it to the first to ask.
    public static void PropAsk(string key)
    {
        if (!Client) { PropTake(key, Me, null); return; }
        Keep(_asks, rid =>
        {
            var p = Event.NewPacket(72, GlobalTargets.OnlyServer);
            p.Packet.WriteByte(PropAskMsg);
            p.Packet.WriteInt(rid);
            p.Packet.WriteString(key);
            Event.Send(p);
        });
    }

    static bool PropTake(string key, ulong who, BoltConnection from)
    {
        if (string.IsNullOrEmpty(key) || !Props.Take(key)) return false;
        if (who == Me && who != 0) Props.Gone(key, true);
        if (!Online) return true;
        if (who == Me || from == null) PropSend(key, who, 0, null);
        // Everyone sees it go; the one who took it is told until they say they have it.
        // (The first send happens before the grant is kept: that one goes to everyone, the resends only to them.)
        else Keep(_grants, gid => PropSend(key, who, gid, Kept(gid) ? from : null));
        return true;
    }

    static void PropSend(string key, ulong who, int gid, BoltConnection to)
    {
        if (!Online) return;
        var p = To(88, to);
        p.Packet.WriteByte(PropMsg);
        p.Packet.WriteString(key);
        p.Packet.WriteULong(who);
        p.Packet.WriteInt(gid);
        Event.Send(p);
    }

    // Taking the sticks of a drone nobody flies.
    public static void ClaimAsk(Drone d)
    {
        if (!Client) { Own(d, Me, false, null); return; }
        var p = Event.NewPacket(8, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(ClaimAskMsg);
        p.Packet.WriteInt(d.Id);
        Event.Send(p);
    }

    // A guest looks through a drone's camera (said again now and then while they do), or stopped.
    public static void Eyes(int id, bool on)
    {
        if (!Client || !Online) return;
        var p = Event.NewPacket(6, GlobalTargets.OnlyServer);
        p.Packet.WriteByte(EyesMsg);
        p.Packet.WriteInt(id);
        p.Packet.WriteBool(on);
        Event.Send(p);
    }

    // Host: the first to ask gets it.
    static void Picked(Drone d, ulong who, BoltConnection from)
    {
        if (d == null || d.Packing || d.Gone) return;
        if (d.Owner != 0 && d.Owner != who && Core.PlayerById(d.Owner) && d.Flying) return;
        Own(d, who, true, from);
    }

    // Stripping a wreck, taping it or a fresh battery: the host lets only the first to ask do it.
    public static void UseAsk(Drone d, int act)
    {
        if (!Client) { Use(d, act, Me, null); return; }
        var id = d.Id;
        Keep(_asks, rid =>
        {
            var p = Event.NewPacket(16, GlobalTargets.OnlyServer);
            p.Packet.WriteByte(UseAskMsg);
            p.Packet.WriteInt(rid);
            p.Packet.WriteInt(id);
            p.Packet.WriteInt(act);
            Event.Send(p);
        });
    }

    // Host: still needed, so it is theirs. Only they pay or get the parts; everyone sees the drone change.
    static void Use(Drone d, int act, ulong who, BoltConnection from)
    {
        if (d == null || d.Gone || d.Packing || who == 0 || !Fleet.Needs(d, act)) return;
        int load = d.Load, count = d.Count;
        var at = d.Center3;
        if (who == Me) Fleet.Used(act, load, count, at);
        else if (Online && from != null)
            Keep(_grants, gid =>
            {
                var p = Event.NewPacket(44, from);
                p.Packet.WriteByte(UsedMsg);
                p.Packet.WriteULong(who);
                p.Packet.WriteInt(act);
                p.Packet.WriteInt(load);
                p.Packet.WriteInt(count);
                V3(p.Packet, at);
                p.Packet.WriteInt(gid);
                Event.Send(p);
            });
        Fleet.Apply(d, act);
    }

    static void Own(Drone d, ulong who, bool pack, BoltConnection from)
    {
        if (d == null || d.Gone) return;
        if (!pack && d.Owner != 0 && d.Owner != who && Core.PlayerById(d.Owner)) return;
        if (pack) Fleet.Picked(d, who);
        else d.Owner = who;
        if (!Online) return;
        var id = d.Id;
        // Picked up by a guest: everyone sees it go, and they are told until they say so (they fold it into their hands).
        if (pack && who != Me && from != null)
            Keep(_grants, gid => SendOwn(id, who, true, gid, Kept(gid) ? from : null));
        else Twice(() => SendOwn(id, who, pack, 0, null));
    }

    static void SendOwn(int id, ulong who, bool pack, int gid, BoltConnection to)
    {
        var p = To(20, to);
        p.Packet.WriteByte(PickedMsg);
        p.Packet.WriteInt(id);
        p.Packet.WriteULong(who);
        p.Packet.WriteBool(pack);
        p.Packet.WriteInt(gid);
        Event.Send(p);
    }

    public static void Remove(Drone d)
    {
        d.Gone = true;
        Fleet.Remove(d);
        Forget(d.Id);
        if (!Online) return;
        var id = d.Id;
        Twice(() => SendRemove(id));
    }

    static void SendRemove(int id)
    {
        var p = Event.NewPacket(8, Out);
        p.Packet.WriteByte(RemoveMsg);
        p.Packet.WriteInt(id);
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
                if (from != null) Greet(from).RunCoro();
                break;
            case DoneMsg when Client:
                Done(packet);
                break;
            case AckMsg when !Client:
                Done(_grants, packet.ReadInt());
                break;
            case AnsMsg when Client:
                Done(_asks, packet.ReadInt());
                break;
            case WhoMsg:
            {
                var d = Fleet.Find(packet.ReadInt());
                if (d != null && !d.Gone) Spawn(d, Client ? null : from);
                break;
            }
            case PropAskMsg when !Client:
            {
                var rid = packet.ReadInt();
                var key = packet.ReadString();
                var who = PlayerOf(from);
                if (who == 0 || Repeat(who, rid, from)) break;
                // (Someone else was first: at least this one now sees it gone.)
                if (!PropTake(key, who, from) && Props.Taken.Contains(key)) PropSend(key, 0, 0, from);
                break;
            }
            case PropMsg when Client:
            {
                var key = packet.ReadString();
                var who = packet.ReadULong();
                var gid = packet.ReadInt();
                Props.Gone(key, who == Me && who != 0 && gid != 0 && Fresh(gid));
                break;
            }
            case SpawnMsg:
            {
                var d = new Drone { Id = packet.ReadInt(), Owner = packet.ReadULong(), Pos = V3(packet), Yaw = packet.ReadFloat(), Battery = packet.ReadFloat(), Load = packet.ReadInt(), Count = packet.ReadInt(), Open = packet.ReadFloat(), Mode = (Mode)packet.ReadByte(), Hp = packet.ReadFloat(), Wet = packet.ReadBool() };
                if (_removed.Contains(d.Id)) break;
                if (Fleet.Find(d.Id) is { } known)
                {
                    if (!known.Local) { known.Load = d.Load; known.Count = d.Count; }
                    break;
                }
                d.Heard(d.Pos, Vector3.zero, d.Yaw, d.Cam, d.Mode, d.Mode is Mode.Landed or Mode.Broken ? 0 : 1, d.Open, d.Battery, d.Hp, d.Wet);
                Fleet.All.Add(d);
                d.Build();
                if (!Client) Spawn(d);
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
                if (d == null) { Unknown(id, from); break; }
                if (d.Local) break;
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
                var id = packet.ReadInt();
                var d = Fleet.Find(id);
                int load = packet.ReadInt(), count = packet.ReadInt();
                var battery = Mathf.Clamp01(packet.ReadFloat());
                if (d == null) { Unknown(id, from); break; }
                if (Client) { d.Load = load; d.Count = count; d.Battery = battery; }
                else State(d, load, count, battery);
                break;
            }
            case PickAskMsg when !Client:
            {
                var rid = packet.ReadInt();
                var d = Fleet.Find(packet.ReadInt());
                var who = PlayerOf(from);
                if (who == 0 || Repeat(who, rid, from)) break;
                Picked(d, who, from);
                break;
            }
            case UseAskMsg when !Client:
            {
                var rid = packet.ReadInt();
                var d = Fleet.Find(packet.ReadInt());
                var act = packet.ReadInt();
                var who = PlayerOf(from);
                if (who == 0 || Repeat(who, rid, from)) break;
                Use(d, act, who, from);
                break;
            }
            case UsedMsg when Client:
            {
                var who = packet.ReadULong();
                int act = packet.ReadInt(), load = packet.ReadInt(), count = packet.ReadInt();
                var at = V3(packet);
                var gid = packet.ReadInt();
                if (who == Me && Fresh(gid)) Fleet.Used(act, load, count, at);
                break;
            }
            case ClaimAskMsg when !Client:
                Own(Fleet.Find(packet.ReadInt()), PlayerOf(from), false, from);
                break;
            case EyesMsg when !Client:
            {
                var d = Fleet.Find(packet.ReadInt());
                var on = packet.ReadBool();
                if (d != null) Drones.Eyes.Heard(d, PlayerOf(from), on);
                break;
            }
            case PickedMsg when Client:
            {
                var id = packet.ReadInt();
                var d = Fleet.Find(id);
                var who = packet.ReadULong();
                var pack = packet.ReadBool();
                var gid = packet.ReadInt();
                var mine = who == Me && who != 0 && gid != 0;
                if (d == null)
                {
                    // (Already folded away here: just say so. Not known yet: ask, and take the grant when it comes again.)
                    if (mine && _removed.Contains(id)) Fresh(gid);
                    else Unknown(id, from);
                    break;
                }
                if (mine && !Fresh(gid)) break;
                if (pack) Fleet.Picked(d, who);
                else d.Owner = who;
                break;
            }
            case RemoveMsg:
            {
                var id = packet.ReadInt();
                var d = Fleet.Find(id);
                var first = !_removed.Contains(id);
                if (d != null) { d.Gone = true; Fleet.Remove(d); }
                Forget(id);
                // (Sent twice by whoever removed it: passed on once.)
                if (!Client && first) Twice(() => SendRemove(id));
                break;
            }
            case HurtMsg:
            {
                var id = packet.ReadInt();
                var amount = packet.ReadFloat();
                var blast = packet.ReadBool();
                var d = Fleet.Find(id);
                if (d == null) { Unknown(id, from); break; }
                if (d.Local) d.Hurt(amount, blast);
                else if (!Client) SendHurt(id, amount, blast);
                break;
            }
            case FixMsg:
            {
                var id = packet.ReadInt();
                var d = Fleet.Find(id);
                if (d != null) d.Repaired();
                else Unknown(id, from);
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

// Bolt reports some SonsSdk packets as lost (they are raw, so Bolt never gets its own record of them) and then throws a
// NullReferenceException in EventChannel.Lost for each, with a stack trace in the log. The lost "packet" Bolt gets
// for them is null; skip those. Bolt's own packets go through unchanged. Several mods patching this is harmless.
[HarmonyPatch(typeof(BoltConnection), "PacketLost")]
static class SdkPacketLostFix
{
    static bool Prefix(Bolt.Packet packet) => packet != null;
}
