using TheForest.Utils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace Drones;

// The local player with the controller in their hands: launching, giving orders, and flying through the drone's eyes.
public static class Pilot
{
    public static Drone Fpv;
    // Tests fly without a keyboard: strafe, climb, forward, turn (deg/s).
    public static Vector4? Auto;
    public static float MouseSens = 0.09f, PadSens = 150, Fov = 84, HoldToBlow = 1.1f;
    public static readonly Mode[] Cycle = { Mode.Hover, Mode.Follow, Mode.Orbit, Mode.Bird, Mode.Return };
    static Camera _cam, _main;
    static int _mask;
    static float _health, _pressAt = -1, _enteredAt, _findAt;
    static Drone _want, _near;
    static Vector3 _body;
    static bool _locked;

    public static Camera FpvCam => Fpv != null ? _cam : null;
    public static Vector3 Ears => _main ? _main.transform.position : Camera.main ? Camera.main.transform.position : Vector3.zero;
    public static float Arming => Fpv != null && _pressAt >= 0 && Payload.Explosive(Fpv) ? Mathf.Clamp01((Time.time - _pressAt - 0.25f) / (HoldToBlow - 0.25f)) : 0;

    // The drone the controller talks to: mine, else the nearest one nobody flies.
    public static Drone Target
    {
        get
        {
            var mine = Fleet.Mine;
            if (mine != null) return mine;
            if (Time.time < _findAt) return _near is { Gone: false, Broken: false } n ? n : null;
            _findAt = Time.time + 0.5f;
            _near = null;
            var me = LocalPlayer.Transform;
            if (!me) return null;
            var best = Drone.Range * Drone.Range * 0.49f;
            foreach (var d in Fleet.All)
            {
                if (d.Gone || d.Packing || d.Broken || d.Owner != 0 && Core.PlayerById(d.Owner)) continue;
                var s = (d.Pos - me.position).sqrMagnitude;
                if (s < best) { best = s; _near = d; }
            }
            return _near is { Broken: false } ok ? ok : null;
        }
    }

    public static void Reset()
    {
        if (Fpv != null) Exit(false);
        _want = _near = null;
        if (_cam) Object.Destroy(_cam.gameObject);
        _cam = null;
    }

    public static void Tick()
    {
        if (Fpv != null) { Fly(); return; }
        if (_want != null)
        {
            if (_want.Owner == Net.Me) { var w = _want; _want = null; Enter(w); }
            else if (_want.Gone) _want = null;
            return;
        }
        if (!Items.Holding || !LocalPlayer.IsInWorld) return;
        var map = Sons.Input.InputSystem.InputMapping.@default;
        var d = Target;
        if (map.PrimaryAction.WasPressedThisFrame())
        {
            if (d == null) Fleet.Launch();
            else if (!d.Tossing && !d.Packing)
            {
                if (d.Owner == Net.Me) Enter(d);
                else { _want = d; Net.ClaimAsk(d); }
            }
        }
        if (d == null || d.Tossing || d.Packing) return;
        if (map.Reload.WasPressedThisFrame())
        {
            if (d.Owner != Net.Me) { Net.ClaimAsk(d); return; }
            var i = Array.IndexOf(Cycle, d.Mode);
            var next = Cycle[(i + 1) % Cycle.Length];
            d.SetMode(next);
            Fx.UiClick();
            Legend.Pulse();
            Hand.Pulse();
        }
        if (map.SecondaryAction.WasPressedThisFrame() && d.Owner == Net.Me) Payload.Drop(d);
    }

    // ---------------------------------------------------------------- through the drone's eyes

    static Camera Cam()
    {
        if (_cam) return _cam;
        var main = Camera.main;
        if (!main) return null;
        var go = new GameObject("DronesFpv");
        Object.DontDestroyOnLoad(go);
        go.SetActive(false);
        _cam = go.AddComponent<Camera>();
        _cam.CopyFrom(main);
        var hd = go.AddComponent<HDAdditionalCameraData>();
        main.GetComponent<HDAdditionalCameraData>()?.CopyTo(hd);
        _cam.depth = main.depth + 10;
        _cam.nearClipPlane = 0.04f;
        _cam.fieldOfView = Fov;
        return _cam;
    }

    public static void Enter(Drone d)
    {
        if (d == null || Fpv != null || !Cam()) return;
        _main = Camera.main;
        Fpv = d;
        _enteredAt = Time.time;
        _pressAt = -1;
        _health = LocalPlayer.Vitals ? LocalPlayer.Vitals.GetHealth() : 0;
        _body = LocalPlayer.Transform.position;
        if (d.Flying) d.SetMode(Mode.Manual);
        d.Stick = Vector3.zero;
        d.Turn = 0;
        _cam.CopyFrom(_main);
        _cam.depth = _main.depth + 10;
        _cam.nearClipPlane = 0.04f;
        _cam.fieldOfView = Fov;
        _cam.targetTexture = null;
        Place();
        _cam.gameObject.SetActive(true);
        _mask = _main.cullingMask;
        _main.cullingMask = 0;
        Eyes.Open(d, _cam);
        Lock(true);
        Hud(false);
        Osd.Cut(0.45f);
        Fx.UiClick();
    }

    public static void Exit(bool lost)
    {
        var d = Fpv;
        Fpv = null;
        _pressAt = -1;
        Eyes.Shut();
        if (_cam) _cam.gameObject.SetActive(false);
        if (_main) _main.cullingMask = _mask;
        _main = null;
        Lock(false);
        if (d != null) Hud(true);
        if (d != null)
        {
            d.Stick = Vector3.zero;
            d.Turn = 0;
            d.Boost = false;
            if (!d.Gone && d.Mode == Mode.Manual) d.SetMode(Mode.Hover);
        }
        Osd.Cut(lost ? 0.9f : 0.3f, lost);
    }

    // The body stays where it stood, controller in hand; the mouse and keys are the drone's.
    static void Lock(bool on)
    {
        if (on == _locked) return;
        _locked = on;
        var fp = LocalPlayer.FpCharacter;
        if (!fp) return;
        try
        {
            if (on) fp.LockView(true, true, false);
            else fp.UnLockView();
            fp.MovementLocked = on;
        }
        catch (Exception e) { Core.Err(e); }
    }

    // The camera's picture is the drone's: the player's own HUD (map, vitals) goes away meanwhile, as in a cutscene.
    static void Hud(bool on)
    {
        try { Sons.Gui.UiManager.SetShowHud(on); }
        catch (Exception e) { Core.Err(e); }
    }

    static float Axis(InputAction a, Key neg, Key pos)
    {
        try { return Mathf.Clamp(a.ReadValue<float>(), -1, 1); }
        catch
        {
            var kb = Keyboard.current;
            if (kb == null) return 0;
            return (kb[pos].isPressed ? 1 : 0) - (kb[neg].isPressed ? 1 : 0);
        }
    }

    public static void Lost(Drone d)
    {
        if (Fpv == d) Exit(true);
    }

    public static void Bumped(Drone d, float k)
    {
        if (Fpv == d) Osd.Shake(k);
    }

    static void Fly()
    {
        var d = Fpv;
        var vitals = LocalPlayer.Vitals;
        var hurt = vitals && vitals.GetHealth() < _health - 0.5f;
        if (vitals) _health = vitals.GetHealth();
        if (d.Gone || d.Owner != Net.Me || !Items.Holding || LocalPlayer.IsInInventory || hurt || vitals && vitals.GetHealth() <= 0)
        {
            Exit(d.Gone);
            return;
        }
        var map = Sons.Input.InputSystem.InputMapping.@default;
        var free = LocalPlayer.IsInWorld && Time.time - _enteredAt > 0.15f;
        if (!free)
        {
            d.Stick = Vector3.zero;
            d.Turn = 0;
            d.Boost = false;
            return;
        }
        var up = Auto?.y ?? (map.Jump.IsPressed() ? 1 : 0) - (map.Crouch.IsPressed() ? 1 : 0);
        d.Stick = Auto is { } auto ? new Vector3(auto.x, auto.y, auto.z) : new Vector3(Axis(map.Horizontal, Key.A, Key.D), up, Axis(map.Vertical, Key.S, Key.W));
        if (d.Stick.sqrMagnitude > 1) d.Stick = d.Stick.normalized;
        d.Boost = map.Run.IsPressed();
        var look = Mouse.current?.delta.ReadValue() * MouseSens ?? Vector2.zero;
        if (Gamepad.current is { } pad) look += pad.rightStick.ReadValue() * PadSens * Time.deltaTime;
        var dt = Mathf.Max(Time.deltaTime, 1e-4f);
        d.Turn = Auto?.w ?? look.x / dt;
        d.Cam = Mathf.Clamp(d.Cam - look.y, -30, 90);
        // Sat on the ground it waits for the throttle; an empty battery brings it down whatever the sticks say.
        if (!d.Flying ? up > 0 && d.Battery > 0 : d.Mode == Mode.Land ? d.Battery > 0 : d.Mode != Mode.Manual) d.SetMode(Mode.Manual);

        // A click lets one go; held, everything aboard goes off with the drone.
        if (map.PrimaryAction.WasPressedThisFrame()) _pressAt = Time.time;
        if (_pressAt >= 0)
        {
            if (Arming >= 1)
            {
                _pressAt = -1;
                Payload.Kamikaze(d);
                if (Fpv != null) Exit(true);
                return;
            }
            if (!map.PrimaryAction.IsPressed())
            {
                if (Time.time - _pressAt < 0.3f) Payload.Drop(d);
                _pressAt = -1;
            }
        }
        if (map.Take.WasPerformedThisFrame()) Exit(false);
    }

    static void Place()
    {
        var d = Fpv;
        if (d == null || !_cam || !d.CamPoint) return;
        _cam.transform.SetPositionAndRotation(d.CamPoint.position + Osd.ShakeOffset, d.CamRot);
    }

    public static void Late()
    {
        Eyes.Hold();
        if (Fpv == null) return;
        Place();
        Eyes.Look(Fpv);
        // (The game may let the body slide off: put back.)
        var me = LocalPlayer.Transform;
        if (me && (Core.Flat(me.position - _body)).sqrMagnitude > 0.01f) me.position = new Vector3(_body.x, me.position.y, _body.z);
    }
}
