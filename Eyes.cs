using AdvancedTerrainGrass;
using Endnight.Utilities;
using Sons.Player;
using TheForest.Utils;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Drones;

// The island around whoever looks through a drone. The game shows camps, trees and grass, and wakes up creatures, only
// near the one point it takes for the viewer, which is the player's body. While flying through the drone's camera that
// point goes along with the drone, the way the game's own free camera does it.
// Creatures live on the host: for a guest's drone the host puts one of the game's extra viewers where the drone is.
public static class Eyes
{
    // Said again this often while looking (a message can get lost), and given up on after this long without a word.
    const float Every = 2, Forget = 7;
    // After coming back from afar, the ground under the body gets this long to come back too.
    const float Settle = 6;
    // Further than this from the body, what it stands on may be put away.
    const float Far = 60;

    sealed class Viewer
    {
        public Transform At;
        public ulong Who;
        public float Until;
    }

    static readonly Dictionary<int, Viewer> _viewers = new();
    static readonly List<int> _done = new();
    static Camera _cam, _grassCam;
    static int _told;
    static float _tellAt, _holdUntil;
    static bool _far;
    static Vector3 _body;

    // ---------------------------------------------------------------- the pilot

    public static void Open(Drone d, Camera cam)
    {
        Shut();
        _cam = cam;
        ActiveWorldLocation.RegisterCamera(cam);
        ActiveWorldLocation.SetTarget(cam.transform);
        // (The grass alone goes by a camera of its own.)
        if (GrassManager.GetInstance() is { } g && g)
        {
            _grassCam = g.Cam;
            Grass(cam);
        }
        // (Off again while the last flight's ground was still coming back: the body still belongs where it stood then.)
        if (Time.time >= _holdUntil) Stand();
        _far = false;
        _told = d.Id;
        _tellAt = Time.time + Every;
        Net.Eyes(_told, true);
    }

    public static void Shut()
    {
        if (_told != 0) Net.Eyes(_told, false);
        _told = 0;
        if (_cam is null) return;
        if (_cam)
        {
            ActiveWorldLocation.RemoveTarget(_cam.transform);
            ActiveWorldLocation.UnregisterCamera(_cam);
        }
        _cam = null;
        Grass(_grassCam);
        _grassCam = null;
        if (_far) _holdUntil = Time.time + Settle;
    }

    // Where the body stands; in the middle of a jump, where it will land.
    static void Stand()
    {
        var me = LocalPlayer.Transform;
        if (!me) return;
        _body = me.position;
        if (Under(_body, 60, out var y)) _body.y = Mathf.Min(_body.y, y);
    }

    static bool Under(Vector3 p, float down, out float y)
    {
        var there = Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, down + 0.5f, Core.Solid, QueryTriggerInteraction.Ignore);
        y = there ? hit.point.y : p.y;
        return there;
    }

    static void Grass(Camera cam)
    {
        if (!cam || GrassManager.GetInstance() is not { } g || !g) return;
        g.Cam = cam;
        g.CamTransform = cam.transform;
    }

    // Each frame while looking through it.
    public static void Look(Drone d)
    {
        if (_told == 0) return;
        _far |= (d.Pos - _body).sqrMagnitude > Far * Far;
        if (Time.time < _tellAt) return;
        _tellAt = Time.time + Every;
        Net.Eyes(_told, true);
    }

    // The body never drops through a floor or rock that was put away while its eyes were elsewhere.
    public static void Hold()
    {
        var looking = _told != 0;
        if (looking ? !_far : Time.time >= _holdUntil) return;
        var me = LocalPlayer.Transform;
        if (!me) return;
        var at = me.position;
        // (Its floor is back, or it walked off.)
        if (!looking && ((Core.Flat(at - _body)).sqrMagnitude > 1 || Under(_body, 0.4f, out _))) { _holdUntil = 0; return; }
        if (at.y > _body.y - 0.25f) return;
        me.position = new Vector3(at.x, _body.y, at.z);
        if (LocalPlayer.Rigidbody is { } rb && rb && !rb.isKinematic) rb.velocity = Vector3.zero;
    }

    // ---------------------------------------------------------------- the host

    // A guest began, still is, or stopped looking through a drone.
    public static void Heard(Drone d, ulong who, bool on)
    {
        if (!on)
        {
            if (_viewers.TryGetValue(d.Id, out var had) && had.Who == who) Drop(d.Id);
            return;
        }
        if (who == 0 || d.Owner != who || d.Gone) return;
        if (!_viewers.TryGetValue(d.Id, out var v) || !v.At)
        {
            var go = new GameObject("DroneViewer");
            Object.DontDestroyOnLoad(go);
            go.transform.position = d.Pos;
            go.AddComponent<PlayerViewLocation>();
            _viewers[d.Id] = v = new Viewer { At = go.transform };
        }
        v.Who = who;
        v.Until = Time.time + Forget;
    }

    public static void Tick()
    {
        if (_viewers.Count == 0) return;
        _done.Clear();
        foreach (var (id, v) in _viewers)
        {
            var d = Fleet.Find(id);
            if (d == null || d.Gone || d.Owner != v.Who || !v.At || Time.time > v.Until) { _done.Add(id); continue; }
            v.At.SetPositionAndRotation(d.Pos, d.CamRot);
        }
        foreach (var id in _done) Drop(id);
    }

    static void Drop(int id)
    {
        if (_viewers.Remove(id, out var v) && v.At) Object.Destroy(v.At.gameObject);
    }

    public static void Clear()
    {
        Shut();
        _holdUntil = 0;
        foreach (var id in _viewers.Keys.ToList()) Drop(id);
    }
}
