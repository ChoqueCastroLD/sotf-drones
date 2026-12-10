using System.Collections;
using Sons.TerrainDetail;
using RedLoader;
using SonsSdk;
using UnityEngine;

namespace Drones;

// The game only gives trees colliders near the players, and only round the first few metres of the trunk. A drone
// flies everywhere and up into the crowns, so it has its own picture of every tree on the island: trunk and crown,
// sized from the tree's own model, kept on a grid and asked only round where a drone is.
public static class Trees
{
    sealed class Kind
    {
        public float H, R, Trunk, From;
        public bool Cone;
    }

    const float Cell = 16;
    // Of the crown's drawn width, the part with branches solid enough to stop a drone.
    public static float Branches = 0.5f;

    static readonly List<Kind> _kinds = new();
    static readonly Dictionary<IntPtr, int> _kindOf = new();
    static readonly Dictionary<long, List<int>> _grid = new();
    static Vector3[] _pos;
    static float[] _scale;
    static int[] _kind;
    static WorldObjectLocator[] _loc;
    static bool _building, _ready;

    public static void Close()
    {
        _grid.Clear();
        _kinds.Clear();
        _kindOf.Clear();
        _pos = null;
        _scale = null;
        _kind = null;
        _loc = null;
        _ready = _building = false;
    }

    public static void Build()
    {
        if (_ready || _building) return;
        _building = true;
        Fill().RunCoro();
    }

    static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    // A few milliseconds a frame, so loading a game never stalls on it.
    static IEnumerator Fill()
    {
        var gen = _grid;
        Il2CppSystem.Collections.Generic.List<WorldObjectLocator> all = null;
        try { if (WorldObjectLocatorManager.TryGetInstance(out var m) && m) all = m.GetAllTreesFromLocators(); }
        catch (Exception e) { Core.Err(e); }
        if (all == null) { _building = false; yield break; }
        var n = all.Count;
        _pos = new Vector3[n];
        _scale = new float[n];
        _kind = new int[n];
        _loc = new WorldObjectLocator[n];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < n; i++)
        {
            if (!_building || gen != _grid) yield break;
            try
            {
                var t = all[i];
                _loc[i] = t;
                _pos[i] = t.Position;
                _scale[i] = t._scale.y;
                _kind[i] = KindOf(t);
                var k = Key(Mathf.FloorToInt(_pos[i].x / Cell), Mathf.FloorToInt(_pos[i].z / Cell));
                if (!_grid.TryGetValue(k, out var list)) _grid[k] = list = new List<int>(8);
                list.Add(i);
            }
            catch (Exception e) { Core.Err(e); _kind[i] = -1; }
            if ((i & 255) == 255 && clock.ElapsedMilliseconds > 4) { yield return null; clock.Restart(); }
        }
        _ready = true;
        _building = false;
        Core.Log($"{n} trees, {_kinds.Count} kinds");
    }

    // Height, crown and trunk of one kind of tree, measured once from its nearest model.
    static int KindOf(WorldObjectLocator t)
    {
        var data = t._data;
        var key = data ? data.Pointer : IntPtr.Zero;
        if (_kindOf.TryGetValue(key, out var k)) return k;
        var kind = new Kind { H = 20, R = 3, Trunk = 0.35f, From = 0.15f, Cone = true };
        try
        {
            var pf = t.GetActiveSpawnPrefab(0);
            if (pf)
            {
                var b = new Bounds(Vector3.zero, Vector3.zero);
                foreach (var mf in pf.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh) continue;
                    var mb = mf.sharedMesh.bounds;
                    var m = pf.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    for (var c = 0; c < 8; c++)
                        b.Encapsulate(m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3(c & 1, c >> 1 & 1, c >> 2 & 1) * 2 - Vector3.one)));
                }
                var trunk = 0f;
                foreach (var cap in pf.GetComponentsInChildren<CapsuleCollider>(true))
                {
                    var r = cap.radius * cap.transform.lossyScale.x;
                    if (r < 0.7f) trunk = Mathf.Max(trunk, r);
                }
                var name = pf.name.ToLowerInvariant();
                kind.H = Mathf.Max(2, b.max.y);
                kind.R = (b.size.x + b.size.z) * 0.25f;
                kind.Trunk = trunk > 0 ? trunk * 0.85f : 0.3f;
                // Spruces are cones nearly to the ground; the broad trees carry a round crown higher up.
                kind.Cone = name.Contains("spruce");
                kind.From = kind.Cone ? 0.15f : 0.35f;
                if (kind.R < 1) kind.R = 0;
            }
        }
        catch (Exception e) { Core.Err(e); }
        _kinds.Add(kind);
        return _kindOf[key] = _kinds.Count - 1;
    }

    // How far a ball at p, radius r, is inside the nearest tree, and which way is out (level). false when clear.
    public static bool Hit(Vector3 p, float r, out Vector3 normal, out float depth)
    {
        normal = Vector3.zero;
        depth = 0;
        if (!_ready) return false;
        int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
        for (var x = cx - 1; x <= cx + 1; x++)
        for (var z = cz - 1; z <= cz + 1; z++)
        {
            if (!_grid.TryGetValue(Key(x, z), out var list)) continue;
            foreach (var i in list)
            {
                var ki = _kind[i];
                if (ki < 0) continue;
                var k = _kinds[ki];
                var s = _scale[i];
                var b = _pos[i];
                var up = p.y - b.y;
                var h = k.H * s;
                if (up < -r || up > h + r) continue;
                float dx = p.x - b.x, dz = p.z - b.z;
                var reach = Mathf.Max(k.Trunk * s, k.R * s) + r;
                var d2 = dx * dx + dz * dz;
                if (d2 > reach * reach) continue;
                var solid = up < h * 0.9f ? k.Trunk * s : 0;
                var from = k.From * h;
                if (k.R > 0 && up > from)
                {
                    var f = (up - from) / Mathf.Max(0.1f, h - from);
                    var crown = k.Cone ? 1 - f : Mathf.Sqrt(Mathf.Max(0, 1 - (2 * f - 1) * (2 * f - 1)));
                    solid = Mathf.Max(solid, k.R * s * Branches * crown);
                }
                var d = Mathf.Sqrt(d2);
                var into = solid + r - d;
                if (into <= depth) continue;
                // A felled or burnt tree is not there any more.
                try { if (_loc[i] != null && _loc[i].GetState() != WorldObjectState.Default) continue; } catch { continue; }
                depth = into;
                normal = d > 0.001f ? new Vector3(dx / d, 0, dz / d) : Vector3.forward;
            }
        }
        return depth > 0;
    }

    // The nearest standing tree to p (testing and the console): where it stands, how tall and how wide.
    public static bool Nearest(Vector3 p, float minHeight, out Vector3 at, out float height, out float crown)
    {
        at = Vector3.zero; height = crown = 0;
        if (!_ready) return false;
        var best = float.MaxValue;
        int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
        for (var x = cx - 3; x <= cx + 3; x++)
        for (var z = cz - 3; z <= cz + 3; z++)
        {
            if (!_grid.TryGetValue(Key(x, z), out var list)) continue;
            foreach (var i in list)
            {
                if (_kind[i] < 0) continue;
                var k = _kinds[_kind[i]];
                var h = k.H * _scale[i];
                if (h < minHeight) continue;
                var d = (_pos[i] - p).sqrMagnitude;
                if (d >= best) continue;
                try { if (_loc[i] != null && _loc[i].GetState() != WorldObjectState.Default) continue; } catch { continue; }
                best = d; at = _pos[i]; height = h; crown = k.R * _scale[i];
            }
        }
        return best < float.MaxValue;
    }
}
