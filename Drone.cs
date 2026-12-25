using Sons.Ai.Vail;
using Sons.Weapon;
using TheForest.Utils;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Drones;

public enum Mode : byte { Landed, Hover, Follow, Orbit, Bird, Return, Manual, Land, Broken }

// One drone in the world. Whoever owns it flies it here and tells the others where it is; everyone else draws it
// where they last heard it was, smoothed.
public sealed class Drone
{
    // Flight (metres, seconds). Tunable with drones_tune Drone.<name> <value>.
    public static float Speed = 11, BoostSpeed = 19, Climb = 5, Accel = 14, YawRate = 140, BatterySeconds = 600,
        FollowBack = 5, FollowUp = 4.5f, OrbitRadius = 12, OrbitSpeed = 5, BirdUp = 90, MaxUp = 140, Range = 550, Tilt = 2.2f,
        FlightClear = 0.9f, AutoClear = 3f, Spin = 1700, Radius = 0.28f, Body = 0.07f, Lift = 0.07f,
        // Damage: knocks harder than Scrape (m/s) hurt, harder than Crash blow it up; a weapon's damage per point of health.
        Scrape = 5, Crash = 15.5f, Toughness = 30, CreatureHit = 2.6f;

    public int Id;
    public ulong Owner;
    public Vector3 Pos, Vel;
    public float Yaw, Cam = 10, Battery = 1;
    public int Load, Count;
    public Mode Mode = Mode.Landed;
    public Vector3 Hold, Center;
    public bool Packing, Gone;
    // 1 whole .. 0 broken; a drone that went under water is dead for good.
    public float Hp = 1;
    public bool Wet;
    bool _touch;
    float _smokeAmt = -1;
    public Action Packed;

    // Pilot input (manual): x strafe, y climb, z forward; yaw rate (deg/s); boost.
    public Vector3 Stick;
    public float Turn;
    public bool Boost;

    // 0 folded .. 1 open; 0 still .. 1 full speed.
    public float Open, Spinning;
    public float Ground, Floor, Altitude, Signal = 1, NoiseAt;
    public bool Local => Owner == Net.Me || Owner == 0 && Core.Host;
    public Transform Root, CamPoint;

    Transform _body, _belly;
    readonly Transform[] _arms = new Transform[4], _props = new Transform[4];
    readonly float[] _armOpen = new float[4], _propAngle = new float[4];
    Material _mat;
    Color _emission = Color.black;
    float _tiltX, _tiltZ, _angle, _orbit, _waterAt, _water = float.NegativeInfinity, _sentAt, _bumpAt, _lastSpeed, _brokeAt, _roll;
    Transform _smoke, _sparks;
    Vector3 _netPos, _netVel;
    float _netYaw, _netAt;
    // The raft a landed drone sits on, and where on it: the raft carries it along (it has no weight of its own to ride on).
    Transform _raft;
    Vector3 _onRaft, _raftVel;
    float _raftYaw;
    Collider _under;
    IntPtr _underAt;
    bool _riding;
    // What the others are told it moves at: a drone riding a raft goes with the raft, though it stands still on it.
    public Vector3 NetVel => _riding ? _raftVel : Vel;
    Transform _load;
    int _loadShown = -1, _countShown = -1;
    FMOD.Studio.EventInstance _sound, _fan;
    float _tossT = 1, _grabT = -1;
    Vector3 _tossFrom, _tossTo;
    Action _grabbed;

    // Yaw of each arm when open (in the folded pose they all lie along the body).
    static readonly float[] OpenYaw = { 220, 140, 120, 240 };
    static readonly float[] Delay = { 0.25f, 0.25f, 0, 0 };

    public Vector3 Forward => Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
    public Vector3 Center3 => Pos + Vector3.up * Body;
    public bool UnderWater => Center3.y < _water;
    public bool Flying => Mode != Mode.Landed && Mode != Mode.Broken;
    public bool Broken => Mode == Mode.Broken;
    public bool Tossing => _tossT < 1 || _grabT >= 0;

    // Set down from the hands: a short arc to the ground, then it unfolds and lifts to eye height.
    public void Toss(Vector3 from, Vector3 to)
    {
        _tossFrom = from;
        _tossTo = to;
        _tossT = 0;
        Pos = from;
    }

    // Folded, it flies the last bit into the hands.
    public void Grab(Action done)
    {
        _grabbed = done;
        _grabT = 0;
        _tossFrom = Pos;
    }

    bool Carried(float dt)
    {
        if (_tossT < 1)
        {
            _tossT = Mathf.Min(1, _tossT + dt / 0.5f);
            var t = _tossT;
            var e = 1 - (1 - t) * (1 - t);
            Pos = Vector3.Lerp(_tossFrom, _tossTo, e) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.18f);
            Vel = (_tossTo - _tossFrom) * (2 * (1 - t)) / 0.5f;
            if (_tossT >= 1)
            {
                Pos = _tossTo;
                Vel = Vector3.zero;
                Fx.Bump(Center3, 0.12f);
                Mode = Mode.Hover;
                Hold = _tossTo + Vector3.up * AutoClear;
            }
            Tilted(dt);
            return true;
        }
        if (_grabT < 0) return false;
        _grabT = Mathf.Min(1, _grabT + dt / 0.35f);
        var cam = Camera.main ? Camera.main.transform : LocalPlayer.Transform;
        var hand = cam ? cam.position + cam.forward * 0.4f + Vector3.down * 0.35f : Pos;
        var k = _grabT * _grabT * (3 - 2 * _grabT);
        Pos = Vector3.Lerp(_tossFrom, hand, k) + Vector3.up * (Mathf.Sin(_grabT * Mathf.PI) * 0.12f);
        Vel = Vector3.zero;
        if (_grabT >= 1)
        {
            _grabT = -1;
            Gone = true;
            if (Root) Root.gameObject.SetActive(false);
            var a = _grabbed;
            _grabbed = null;
            a?.Invoke();
        }
        return true;
    }
    public Quaternion CamRot => Quaternion.Euler(Cam, Yaw, -_tiltZ * 0.12f);

    public void Build()
    {
        if (Root || !Items.DroneTemplate) return;
        Root = new GameObject("Drone" + Id).transform;
        Object.DontDestroyOnLoad(Root.gameObject);
        _body = Items.Instance(Items.DroneTemplate, Root, 0);
        _body.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var t in _body.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("DroneArmsModel")) continue;
            var i = t.name[^1] - '1';
            if (i is < 0 or > 3) continue;
            _arms[i] = t;
            _props[i] = t.childCount > 0 ? t.GetChild(0) : null;
        }
        // Our own copy of the material: its emissive spots are the status lights.
        var mesh = _body.GetComponentsInChildren<MeshRenderer>(true);
        if (mesh.Length > 0 && mesh[0].sharedMaterial)
        {
            _mat = new Material(mesh[0].sharedMaterial) { name = "DroneLights" };
            foreach (var r in mesh) r.sharedMaterial = _mat;
        }
        CamPoint = new GameObject("DroneCamera").transform;
        CamPoint.SetParent(_body, false);
        CamPoint.localPosition = new Vector3(0, 0.045f, 0.17f);
        _belly = new GameObject("DroneBelly").transform;
        _belly.SetParent(_body, false);
        _belly.localPosition = new Vector3(0, 0.015f, 0.01f);
        for (var i = 0; i < 4; i++) _armOpen[i] = Open;
        Hitbox();
        Pose();
        Root.position = Pos;
    }

    // The game's own kind of hit box: bullets, arrows, blades and blasts land on it like on anything else.
    void Hitbox()
    {
        try
        {
            var go = new GameObject("DroneHitbox");
            go.SetActive(false);
            var l = LayerMask.NameToLayer("ImpactDetect");
            if (l >= 0) go.layer = l;
            go.transform.SetParent(Root, false);
            go.transform.localPosition = new Vector3(0, Body, 0);
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.3f;
            var node = go.AddComponent<DamageNode>();
            node._collider = col;
            go.SetActive(true);
            var self = this;
            node.RegisterImpactCallback((Action<IImpactSender, IImpactData>)((_, data) => self.Shot(data)));
        }
        catch (Exception e) { Core.Err(e); }
    }

    void Shot(IImpactData data)
    {
        try
        {
            if (Gone || data == null) return;
            var dmg = Mathf.Max(data.OriginalRawDamage, data.RemainingRawDamage);
            if (dmg <= 0) return;
            if (Root) Fx.Bump(Center3, 0.6f);
            // A real hit (a shot, an arrow, a blade, a blast) is the end of it; only a graze or an ember just hurts.
            Net.Hurt(this, dmg >= 5 ? 1 : dmg / Toughness, true);
        }
        catch (Exception e) { Core.Err(e); }
    }

    // ---------------------------------------------------------------- damage (owner)

    // Hurt: it smokes, flies slower and less steady; at nothing left it drops dead, or blows up if it was a blast.
    public void Hurt(float amount, bool blast)
    {
        if (Gone || amount <= 0) return;
        if (Broken)
        {
            if (blast && amount >= 0.5f) Explode();
            return;
        }
        Hp = Mathf.Max(0, Hp - amount);
        if (Hp > 0) return;
        if (blast) Explode();
        else Break(false);
    }

    public void Break(bool wet)
    {
        if (Gone) return;
        Hp = 0;
        Wet |= wet;
        Mode = Mode.Broken;
        _brokeAt = Time.time;
        // (Whatever it brushed while flying is not what it lies on: it falls first.)
        _touch = false;
        Boost = false;
        Pilot.Lost(this);
        Fx.Bump(Center3, 0.8f);
    }

    // Whole again (duct tape): sits where it is, ready to fly.
    public void Repaired()
    {
        if (Gone) return;
        Hp = 1;
        Wet = false;
        if (Broken)
        {
            Mode = Mode.Landed;
            Spinning = 0;
            Vel = Vector3.zero;
            _roll = 0;
        }
    }

    // A small blast of its own; with explosives aboard, those all go off too.
    public void Explode()
    {
        if (Gone) return;
        Pilot.Lost(this);
        var at = Center3;
        if (Payload.Explosive(this)) Payload.Kamikaze(this);
        else Net.Remove(this);
        Net.Boom(at);
    }

    void Knock(float speed)
    {
        if (Broken || speed < Scrape) return;
        if (speed >= Crash) Explode();
        else Hurt((speed - Scrape) / 12, false);
    }

    public void Destroy()
    {
        Fx.Stop(ref _sound);
        Fx.Stop(ref _fan);
        if (_smoke) Object.Destroy(_smoke.gameObject);
        if (_sparks) Object.Destroy(_sparks.gameObject);
        if (Root) Object.Destroy(Root.gameObject);
        if (_mat) Object.Destroy(_mat);
        Root = null;
    }

    // ---------------------------------------------------------------- flight (owner)

    public void Simulate(float dt)
    {
        var me = LocalPlayer.Transform;
        var player = Core.PlayerById(Owner) ?? me;
        if (Gone || Carried(dt)) return;
        Sense(player);
        if (Broken) { Wreck(dt); return; }
        if (Mode != Mode.Landed) Unmoor();
        _riding = Mode == Mode.Landed && Ride(dt);
        // Unfold before the propellers turn; fold once they have stopped.
        var wantOpen = Packing ? 0 : 1;
        var wantSpin = Mode != Mode.Landed && Open > 0.98f && Battery > 0 ? 1 : 0;
        if (Packing || Mode == Mode.Landed) wantSpin = 0;
        Spinning = Mathf.MoveTowards(Spinning, wantSpin, dt / (wantSpin > Spinning ? 0.9f : 1.4f));
        if (Spinning < 0.05f || !Packing) Open = Mathf.MoveTowards(Open, wantOpen, dt / 0.9f);
        if (Packing && Open <= 0 && Spinning <= 0) { Packed?.Invoke(); Packed = null; }
        if (Gone) return;

        if (Spinning > 0.05f && !Commands.Infinite) Battery = Mathf.Max(0, Battery - dt / BatterySeconds * (Boost && Mode == Mode.Manual ? 1.5f : 1) * Spinning);
        if (Battery <= 0 && Mode != Mode.Landed) Mode = Mode.Land;
        if (Signal <= 0 && Mode == Mode.Manual) { Mode = Mode.Return; Pilot.Lost(this); }

        var want = Vector3.zero;
        var wantYaw = Yaw;
        var wantCam = Cam;
        var airborne = Spinning > 0.9f && Mode != Mode.Landed;
        var flat = player ? Core.Flat(player.forward).normalized : Forward;
        if (flat.sqrMagnitude < 0.01f) flat = Forward;
        var clear = AutoClear;
        switch (Mode)
        {
            case Mode.Manual:
            {
                var s = (Boost ? BoostSpeed : Speed) * (0.55f + 0.45f * Hp);
                want = Quaternion.Euler(0, Yaw, 0) * new Vector3(Stick.x, 0, Stick.z) * s + Vector3.up * Stick.y * Climb * (Boost ? 1.6f : 1);
                Yaw += Turn * dt;
                wantYaw = Yaw;
                clear = Stick.y < -0.1f ? 0 : FlightClear;
                break;
            }
            case Mode.Hover:
                want = Seek(Hold, 6);
                break;
            case Mode.Follow when player:
            {
                var target = player.position - flat * FollowBack + Vector3.up * FollowUp;
                want = Seek(target, 16);
                wantYaw = Look(player.position);
                wantCam = Pitch(player.position + Vector3.up);
                break;
            }
            case Mode.Orbit:
            {
                var r = Mathf.Max(3, OrbitRadius);
                _orbit += OrbitSpeed / r * dt;
                var target = new Vector3(Center.x + Mathf.Cos(_orbit) * r, Hold.y, Center.z + Mathf.Sin(_orbit) * r);
                want = Seek(target, 10);
                wantYaw = Look(Center);
                wantCam = Pitch(Center);
                break;
            }
            case Mode.Bird when player:
            {
                var target = player.position + Vector3.up * BirdUp;
                target.y = Mathf.Max(target.y, Core.TerrainY(target) + BirdUp * 0.8f);
                want = Seek(target, 18);
                wantYaw = player.eulerAngles.y;
                wantCam = 90;
                break;
            }
            case Mode.Return when player:
            {
                var spot = player.position + flat * 2.2f;
                var d = Core.Flat(spot - Pos).magnitude;
                var target = spot + Vector3.up * (d > 6 ? Mathf.Max(AutoClear + 1, Pos.y - Floor) : 1.2f);
                if (d > 6) target.y = Mathf.Max(target.y, Floor + AutoClear);
                want = Seek(target, 16);
                wantYaw = d > 3 ? Look(spot) : Look(player.position);
                wantCam = Pitch(player.position + Vector3.up);
                if (d < 0.8f && Pos.y - Floor < 1.6f) Mode = Mode.Land;
                break;
            }
            case Mode.Land:
                want = Seek(new Vector3(Pos.x, Pos.y, Pos.z), 0) + Vector3.down * (Pos.y - Ground > 4 ? 4 : 1.4f);
                clear = 0;
                break;
            case Mode.Follow:
            case Mode.Bird:
            case Mode.Return:
                Mode = Mode.Hover;
                Hold = Pos;
                break;
        }
        // Hurt, it can't hold still: it lurches about.
        if (airborne && Hp < 0.6f)
        {
            var k = (0.6f - Hp) * 7;
            want += new Vector3(Mathf.PerlinNoise(Time.time * 1.3f, Id * 0.1f) - 0.5f, (Mathf.PerlinNoise(Id * 0.1f, Time.time * 1.1f) - 0.5f) * 0.6f, Mathf.PerlinNoise(Time.time * 1.2f, 7 + Id * 0.1f) - 0.5f) * k;
        }
        if (!airborne) want = Vector3.zero;
        Yaw = Mathf.MoveTowardsAngle(Yaw, wantYaw, YawRate * dt);
        Cam = Mathf.MoveTowards(Cam, Mathf.Clamp(wantCam, -30, 90), (Mode == Mode.Manual ? 240 : 70) * dt);
        // Never above the ceiling, gently pushed up when too low for the mode.
        // On its own it keeps off the water; flown or landed into it, it goes under.
        var self = Mode != Mode.Manual && Mode != Mode.Land;
        var up = Pos.y - (self ? Floor : Ground);
        if (airborne && up < clear) want.y = Mathf.Max(want.y, (clear - up) * 3);
        if (Pos.y - Floor > MaxUp) want.y = Mathf.Min(want.y, -(Pos.y - Floor - MaxUp));
        if (self && Pos.y < _water + 0.35f && airborne) want.y = Mathf.Max(want.y, 2);
        var accel = Mode == Mode.Manual ? Accel : Accel * 0.6f;
        Vel = Vector3.MoveTowards(Vel, want, accel * dt);
        if (!_riding) Move(dt);
        if (Gone || Broken) return;
        if ((Mode == Mode.Land || Mode == Mode.Manual && Stick.y < -0.1f) && Pos.y - Ground < 0.06f && Vel.y <= 0.01f) Touchdown();
        Tilted(dt);
    }

    // Dead: the rotors run down and it falls, rolls to a stop, or sinks.
    void Wreck(float dt)
    {
        Spinning = Mathf.MoveTowards(Spinning, 0, dt / 0.5f);
        // Come to rest on a raft, it lies there while the raft moves.
        if (_raft && Ride(dt))
        {
            _riding = true;
            Vel = Vector3.zero;
            Tilted(dt);
            return;
        }
        var under = Pos.y < _water;
        if (under) Vel = Vector3.MoveTowards(Vel, Vector3.down * 0.7f, 8 * dt);
        else Vel += Vector3.down * 9.81f * dt;
        // On the ground it scrapes to a stop and stays put, slope or not (a wreck does not creep downhill).
        // (Resting on its own frame on a slope or a rock, it can sit a little above the ray's ground: touching counts too.)
        var low = Pos.y - Ground < 0.08f;
        if ((low || _touch) && !under)
        {
            var k = Mathf.Exp(-9 * dt);
            Vel.x *= k;
            Vel.z *= k;
            // (Lying on something and no longer sliding, it has come to rest: a little bounce off it does not count.)
            if ((_touch || Vel.y <= 0.5f) && new Vector2(Vel.x, Vel.z).sqrMagnitude < 2.25f)
            {
                Vel = Vector3.zero;
                if (low) Pos.y = Ground;
                _riding = Ride(dt);
                Tilted(dt);
                return;
            }
        }
        _touch = false;
        Unmoor();
        Move(dt);
        if (!Wet && Pos.y < _water - 0.05f) Wet = true;
        Tilted(dt);
    }

    Vector3 Seek(Vector3 target, float max)
    {
        var d = target - Pos;
        var v = d * 1.4f;
        return v.sqrMagnitude > max * max ? v.normalized * max : v;
    }

    float Look(Vector3 at)
    {
        var d = Core.Flat(at - Pos);
        return d.sqrMagnitude < 0.25f ? Yaw : Quaternion.LookRotation(d).eulerAngles.y;
    }

    float Pitch(Vector3 at)
    {
        var d = at - CamPoint.position;
        var flat = Core.Flat(d).magnitude;
        return Mathf.Clamp(-Mathf.Atan2(d.y, Mathf.Max(0.5f, flat)) * Mathf.Rad2Deg, -20, 90);
    }

    // Ground under the drone (one ray), the water (now and then) and the link to the pilot.
    void Sense(Transform player)
    {
        // (With something hanging underneath it sits on that, a little higher.)
        var onSomething = Physics.Raycast(Center3, Vector3.down, out var hit, 300, Core.Solid, QueryTriggerInteraction.Ignore);
        _under = onSomething ? hit.collider : null;
        Ground = (onSomething ? hit.point.y : Core.TerrainY(Pos)) + (Count > 0 ? Lift : 0);
        // Nothing under it and below the land: it fell out of the world (a save from before the ground was there).
        // Back on top. (In a cave or a bunker there is always a floor under it.)
        if (!onSomething && Pos.y < Ground - 0.5f) { Pos.y = Ground; Vel = Vector3.zero; }
        // (Looked up now and then, every frame once it is close to the surface.)
        if (Time.time > _waterAt || Pos.y - _water < 2)
        {
            _waterAt = Time.time + 0.4f;
            _water = Core.WaterTop(Pos);
        }
        Floor = Mathf.Max(Ground, _water);
        Altitude = Pos.y - Floor;
        // Under the surface it shorts out, for good.
        if (!Broken && !Gone && Center3.y < _water) Break(true);
        var d = player ? Vector3.Distance(player.position, Pos) : 0;
        Signal = Mathf.Clamp01(1 - (d - Range * 0.7f) / (Range * 0.3f));
    }

    // Landed on a raft: it stays where it sat down on the deck while the raft moves, until it takes off again. (Anchored
    // once: what the ray finds under it afterwards flickers between the raft's parts, or misses them for a frame, and
    // anchoring again each time let it slip back along the deck and off it. What is under it is looked at again only
    // when that changes.)
    bool Ride(float dt)
    {
        if (!_raft)
        {
            if (!_under || _under.Pointer == _underAt) return false;
            _underAt = _under.Pointer;
            for (var t = _under.transform; t; t = t.parent)
                if (t.GetComponent<Sons.Gameplay.RaftController>()) { _raft = t; break; }
            if (!_raft) return false;
            _onRaft = _raft.InverseTransformPoint(Pos);
            _raftYaw = Mathf.DeltaAngle(_raft.eulerAngles.y, Yaw);
        }
        var was = Pos;
        Pos = _raft.TransformPoint(_onRaft);
        Yaw = _raft.eulerAngles.y + _raftYaw;
        if (dt > 0) _raftVel = (Pos - was) / dt;
        return true;
    }

    void Unmoor()
    {
        _raft = null;
        _underAt = IntPtr.Zero;
        _riding = false;
    }

    // Moves along the velocity, sliding along whatever it touches. A hard knock is heard and felt.
    void Move(float dt)
    {
        var step = Vel * dt;
        var len = step.magnitude;
        if (len < 1e-5f) return;
        var dir = step / len;
        // A creature in the way takes the blow, and so does the drone.
        if (!Broken && Physics.SphereCast(Center3, Radius, dir, out var who, len + 0.02f, Core.Creatures, QueryTriggerInteraction.Ignore)
            && who.collider.GetComponentInParent<VailActor>() is { } actor && actor)
        {
            var speed = Vel.magnitude;
            Pos += dir * Mathf.Max(0, who.distance - 0.02f);
            if (speed > 2 && Time.time > _bumpAt)
            {
                _bumpAt = Time.time + 0.4f;
                Fx.Bump(Center3, Mathf.Clamp01(speed / 14));
                Pilot.Bumped(this, Mathf.Clamp01(speed / 14));
                Net.Strike(actor, speed * CreatureHit);
                // A body is soft but the propellers are not: the drone always comes off worse for it.
                if (speed >= Crash) Explode();
                else Hurt(Mathf.Clamp(speed / 25, 0.08f, 0.9f), false);
            }
            var n = (Center3 - who.point).normalized;
            Vel = Vector3.Reflect(Vel, n) * 0.35f + n * 1.5f;
            return;
        }
        if (Physics.SphereCast(Center3, Radius, dir, out var hit, len + 0.02f, Core.Solid, QueryTriggerInteraction.Ignore))
        {
            Pos += dir * Mathf.Max(0, hit.distance - 0.02f);
            if (hit.normal.y > 0.25f) _touch = true;
            var into = Vector3.Dot(Vel, hit.normal);
            Bang(into);
            Vel -= hit.normal * Mathf.Min(0, into) * 1.25f;
            // In an automatic flight a tree in the way is climbed over.
            if (Mode != Mode.Manual && Mode != Mode.Land) Vel.y = Mathf.Max(Vel.y, 3);
            var rest = Vector3.ProjectOnPlane(step, hit.normal) * 0.6f;
            if (!Physics.SphereCast(Center3, Radius * 0.9f, rest.normalized, out _, rest.magnitude + 0.02f, Core.Solid, QueryTriggerInteraction.Ignore)) Pos += rest;
        }
        else Pos += step;
        // The trees the game left without colliders (all of them, past a few metres up or away from the players).
        if (Trees.Hit(Center3, Radius * 0.85f, out var push, out var depth))
        {
            Pos += push * depth;
            var into = Vector3.Dot(Vel, push);
            Bang(into);
            Vel -= push * Mathf.Min(0, into) * 1.25f;
            if (!Broken && Mode != Mode.Manual && Mode != Mode.Land) Vel.y = Mathf.Max(Vel.y, 3);
        }
        if (Pos.y < Ground)
        {
            if (Vel.y < -4) Bang(Vel.y);
            Pos.y = Ground;
            Vel.y = Mathf.Max(0, Vel.y);
        }
    }

    // A knock against the world: heard, felt in the pilot's view, and taken out of the drone if it was hard.
    void Bang(float into)
    {
        if (into >= -4 || Time.time < _bumpAt) return;
        _bumpAt = Time.time + 0.4f;
        Fx.Bump(Center3, Mathf.Clamp01(-into / 14));
        Pilot.Bumped(this, Mathf.Clamp01(-into / 14));
        Knock(-into);
    }

    void Touchdown()
    {
        Pos.y = Ground;
        Vel = Vector3.zero;
        Mode = Mode.Landed;
        Fx.Bump(Center3, 0.15f);
    }

    public void SetMode(Mode m)
    {
        if (Broken) return;
        Mode = m;
        Hold = Pos;
        if (Hold.y - Floor < AutoClear && m == Mode.Hover) Hold.y = Floor + AutoClear;
        Center = Pos + Forward * OrbitRadius;
        Center.y = Core.TerrainY(Center);
        _orbit = Mathf.Atan2(Pos.z - Center.z, Pos.x - Center.x);
    }

    // ---------------------------------------------------------------- the others' copy

    public void Heard(Vector3 pos, Vector3 vel, float yaw, float cam, Mode mode, float spin, float open, float battery, float hp = 1, bool wet = false)
    {
        Hp = hp;
        Wet = wet;
        if (mode == Mode.Broken && Mode != Mode.Broken) _brokeAt = Time.time;
        _netPos = pos;
        _netVel = vel;
        _netYaw = yaw;
        _netAt = Time.time;
        Cam = cam;
        Mode = mode;
        Spinning = spin;
        Open = open;
        Battery = battery;
        if (!Root || (Pos - pos).sqrMagnitude > 400) { Pos = pos; Yaw = yaw; }
    }

    public void Follow(float dt)
    {
        var age = Mathf.Min(Time.time - _netAt, 0.5f);
        var target = _netPos + _netVel * age;
        Pos = Vector3.Lerp(Pos, target, 1 - Mathf.Exp(-12 * dt));
        Vel = _netVel;
        Yaw = Mathf.LerpAngle(Yaw, _netYaw, 1 - Mathf.Exp(-12 * dt));
        Tilted(dt);
    }

    public bool Due(float hz)
    {
        if (Time.time < _sentAt) return false;
        _sentAt = Time.time + 1 / hz;
        return true;
    }

    // ---------------------------------------------------------------- what it looks like

    void Tilted(float dt)
    {
        var local = Quaternion.Inverse(Quaternion.Euler(0, Yaw, 0)) * Vel;
        var tx = Mathf.Clamp(local.z * Tilt, -28, 28);
        var tz = Mathf.Clamp(-local.x * Tilt, -28, 28);
        var k = 1 - Mathf.Exp(-6 * dt);
        _tiltX = Mathf.Lerp(_tiltX, tx, k);
        _tiltZ = Mathf.Lerp(_tiltZ, tz, k);
    }

    public void Pose()
    {
        if (!Root) return;
        var dt = Time.deltaTime;
        // A hovering drone is never quite still.
        var bob = Spinning > 0.9f ? new Vector3(Mathf.PerlinNoise(Time.time * 0.7f, Id) - 0.5f, Mathf.PerlinNoise(Id, Time.time * 0.9f) - 0.5f, 0) * 0.05f : Vector3.zero;
        // A wreck lies on its side.
        _roll = Mathf.MoveTowards(_roll, Broken ? 24 + Id % 3 * 7 : 0, dt * 90);
        Root.SetPositionAndRotation(Pos + bob, Quaternion.Euler(_tiltX + bob.y * 40, Yaw, _tiltZ + bob.x * 40 + _roll));
        for (var i = 0; i < 4; i++)
        {
            var arm = _arms[i];
            if (!arm) continue;
            // Front arms swing out first, the rear ones follow: each eases out with a little overshoot.
            _armOpen[i] = Mathf.Clamp01((Open - Delay[i]) / (1 - Delay[i]));
            var e = Back(_armOpen[i]);
            arm.localEulerAngles = new Vector3(0, Mathf.LerpUnclamped(0, OpenYaw[i] > 180 ? OpenYaw[i] - 360 : OpenYaw[i], e), 0);
            var prop = _props[i];
            if (!prop) continue;
            _propAngle[i] = (_propAngle[i] + Spinning * Spin * dt * (i % 2 == 0 ? 1 : -1)) % 360;
            // At speed the blades read as a blur: a jitter in their angle instead of a strobe.
            var jitter = Spinning > 0.6f ? UnityEngine.Random.Range(0f, 180f) : 0;
            prop.localEulerAngles = new Vector3(0, _propAngle[i] + jitter, 0);
        }
        Lights();
        // Smoke while hurt, or burnt out; a drowned one spits sparks for a moment.
        // (A hurt one trails a thin smoke; a wreck puts up a plume, thinning out as it burns out.)
        var smoke = Broken ? Mathf.Clamp01(1.2f - (Time.time - _brokeAt) / 40) : 0.35f;
        Fx.Attach(ref _smoke, Fx.Smoke, Root, !Gone && !Wet && (Hp < 0.5f || Broken && Time.time - _brokeAt < 40) && Pos.y > _water, smoke);
        if (_smoke && Mathf.Abs(smoke - _smokeAmt) > 0.1f) { _smokeAmt = smoke; Fx.Amount(_smoke, smoke); }
        Fx.Attach(ref _sparks, Fx.Sparks, Root, !Gone && Broken && Time.time - _brokeAt < 2.5f);
        Payload.Show(this, ref _load, ref _loadShown, ref _countShown, _belly);
        Sound();
    }

    static float Back(float t)
    {
        const float s = 1.4f;
        t -= 1;
        return t * t * ((s + 1) * t + s) + 1;
    }

    // Green while it flies, a slow red blink when the battery is low, off when landed and still.
    void Lights()
    {
        if (!_mat) return;
        Color c;
        if (Broken) c = Color.black;
        else if (Spinning < 0.05f && Mode == Mode.Landed) c = Battery < 0.2f && Mathf.Repeat(Time.time, 1.4f) < 0.2f ? new Color(1, 0.05f, 0.02f) : Color.black;
        else if (Battery < 0.2f) c = Mathf.Repeat(Time.time, 0.8f) < 0.4f ? new Color(1, 0.05f, 0.02f) : Color.black;
        else c = Mathf.Repeat(Time.time + Id * 0.37f, 1.6f) < 0.12f ? new Color(0.6f, 1, 0.7f) : new Color(0.1f, 0.9f, 0.3f) * 0.6f;
        if (c == _emission) return;
        _emission = c;
        _mat.SetColor("_EmissiveColor", c * 5);
    }

    void Sound()
    {
        var on = Spinning > 0.02f && Root;
        if (!on) { Fx.Stop(ref _sound); Fx.Stop(ref _fan); return; }
        var speed = Vel.magnitude;
        var load = Mathf.Clamp01(speed / BoostSpeed + Mathf.Abs(Vel.y) / Climb * 0.3f);
        var at = Pilot.Fpv == this ? Pilot.Ears : Center3;
        var near = Pilot.Fpv == this ? 0.45f : 1;
        Fx.Loop(ref _sound, Fx.Hum, at, Spinning * 1.6f * near, Mathf.Lerp(0.55f, 1.25f + load * 0.45f, Spinning));
        Fx.Loop(ref _fan, Fx.Fan, at, Spinning * (0.35f + load * 0.5f) * near, Mathf.Lerp(0.5f, 1.15f + load * 0.4f, Spinning));
        _lastSpeed = speed;
    }

    public Vector3 Belly => _belly ? _belly.position : Pos;
}
