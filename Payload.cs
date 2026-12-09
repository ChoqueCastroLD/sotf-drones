using Bolt;
using Sons.Items.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Drones;

// What a drone carries under its belly: grenades, molotovs or time bombs, up to three of one kind. Dropped, they fall
// as the real thing and go off where they land; flown into something, they all go off at once.
public static class Payload
{
    public const int Grenade = 381, Molotov = 388, TimeBomb = 417, Max = 3;
    // Held item -> the item whose projectile is the primed object.
    public static readonly Dictionary<int, int> Kinds = new() { { Grenade, 382 }, { Molotov, 389 }, { TimeBomb, 417 } };
    public static float Gravity = 9.81f, Hang = -0.035f, Gap = 0.075f, Scale = 0.85f;

    sealed class Faller
    {
        public Transform T;
        public Vector3 P, V;
        public int Item;
        public bool Real;
        public float Age, Spin;
    }

    static readonly List<Faller> _falling = new();
    static readonly List<(float at, int item, Vector3 pos)> _blasts = new();

    public static void Clear()
    {
        foreach (var f in _falling) if (f.T) Object.Destroy(f.T.gameObject);
        _falling.Clear();
        _blasts.Clear();
    }

    // The items hanging under a drone, rebuilt only when what it carries changes.
    public static void Show(Drone d, ref Transform load, ref int shown, ref int count, Transform belly)
    {
        if (!belly || d.Load == shown && d.Count == count) return;
        shown = d.Load;
        count = d.Count;
        if (load) Object.Destroy(load.gameObject);
        load = null;
        if (d.Load == 0 || d.Count <= 0) return;
        load = new GameObject("DronesLoad").transform;
        load.SetParent(belly, false);
        load.localPosition = new Vector3(0, Hang, 0);
        for (var i = 0; i < d.Count; i++)
        {
            var m = Fx.Model(d.Load, Scale, load);
            m.localPosition = new Vector3((i - (d.Count - 1) * 0.5f) * Gap, 0, 0);
            m.localRotation = Quaternion.Euler(0, 0, 90);
        }
    }

    public static void Attach(Drone d, int item)
    {
        var inv = TheForest.Utils.LocalPlayer.Inventory;
        if (d == null || !inv || !Kinds.ContainsKey(item) || d.Load != 0 && d.Load != item || d.Count >= Max || inv.AmountOf(item) <= 0) return;
        // The host decides, so two players loading the same drone at once both get theirs on (or keep it if it is full).
        Net.UseAsk(d, Fleet.AttachAct(item));
    }

    public static bool Explosive(Drone d) => d != null && d.Count > 0 && Kinds.ContainsKey(d.Load);

    // One lets go: it keeps the drone's speed and falls.
    public static void Drop(Drone d)
    {
        if (d == null || d.Count <= 0 || !d.Local) return;
        var item = d.Load;
        var at = d.Belly + Vector3.down * 0.06f;
        Net.State(d, item, d.Count - 1, d.Battery);
        Fall(item, at, d.Vel, d.Yaw, true);
        Net.Drop(item, at, d.Vel, d.Yaw);
        Fx.Click(at, 1.4f);
    }

    public static void Fall(int item, Vector3 at, Vector3 vel, float yaw, bool real)
    {
        var f = new Faller { Item = item, P = at, V = vel, Real = real, Spin = UnityEngine.Random.Range(-120f, 120f) };
        f.T = Fx.Model(item, Scale, null);
        f.T.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 90));
        _falling.Add(f);
    }

    // Flown into something with explosives aboard: they all go off, one after another, and the drone with them.
    public static void Kamikaze(Drone d)
    {
        if (!Explosive(d) || !d.Local) return;
        var at = d.Center3;
        for (var i = 0; i < d.Count; i++) _blasts.Add((Time.time + i * 0.12f, d.Load, at + UnityEngine.Random.insideUnitSphere * 0.3f));
        Net.State(d, 0, 0, d.Battery);
        Net.Remove(d);
    }

    static int _mask = -1;
    static int Mask
    {
        get
        {
            if (_mask != -1) return _mask;
            var m = Core.Solid;
            foreach (var n in new[] { "Character" })
            {
                var l = LayerMask.NameToLayer(n);
                if (l >= 0) m |= 1 << l;
            }
            return _mask = m;
        }
    }

    public static void Tick()
    {
        var dt = Time.deltaTime;
        for (var i = _falling.Count - 1; i >= 0; i--)
        {
            var f = _falling[i];
            f.Age += dt;
            f.V += Vector3.down * Gravity * dt;
            f.V *= 1 - 0.08f * dt;
            var step = f.V * dt;
            var hit = Physics.Raycast(f.P, step.normalized, out var h, step.magnitude + 0.05f, Mask, QueryTriggerInteraction.Ignore);
            var water = Core.WaterTop(f.P);
            if (hit || f.P.y < water || f.Age > 25)
            {
                var at = hit ? h.point + h.normal * 0.12f : f.P;
                if (f.Real) Prime(f.Item, at, Vector3.ClampMagnitude(f.V * 0.2f, 3), f.Item == Grenade);
                if (f.T) Object.Destroy(f.T.gameObject);
                _falling.RemoveAt(i);
                continue;
            }
            f.P += step;
            if (f.T) f.T.SetPositionAndRotation(f.P, f.T.rotation * Quaternion.Euler(f.Spin * dt, 0, 0));
        }
        for (var i = _blasts.Count - 1; i >= 0; i--)
        {
            if (Time.time < _blasts[i].at) continue;
            Prime(_blasts[i].item, _blasts[i].pos, Vector3.zero, true);
            _blasts.RemoveAt(i);
        }
    }

    // The game's own primed object, made where it landed: grenades burst on impact, molotovs break and burn,
    // a time bomb keeps its own fuse.
    static void Prime(int item, Vector3 at, Vector3 vel, bool now)
    {
        if (!Kinds.TryGetValue(item, out var ammo)) return;
        var prefab = ItemDatabaseManager.ItemById(ammo)?._ammoProperties?.ProjectileInfo?.impactObject;
        if (!prefab) return;
        GameObject go = null;
        var rot = Quaternion.Euler(0, UnityEngine.Random.Range(0, 360f), 0);
        if (Net.Online)
            try { var e = BoltNetwork.Instantiate(prefab.gameObject, at, rot); if (e) go = e.gameObject; }
            catch (Exception x) { Core.Err(x); }
        if (!go) go = Object.Instantiate(prefab.gameObject, at, rot);
        go.SetActive(true);
        if (go.GetComponent<Rigidbody>() is { } rb && !rb.isKinematic) rb.velocity = vel;
        if (go.GetComponent<global::Molotov>() is { } mol)
        {
            mol.isLit = true;
            try { mol.BreakBottle(); } catch (Exception x) { Core.Err(x); }
            return;
        }
        if (now && go.GetComponentInChildren<global::Bomb>() is { } bomb)
            try { bomb.Explode(); } catch (Exception x) { Core.Err(x); }
    }
}
