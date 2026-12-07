using TheForest.Utils;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace Drones;

// The controller's own screen, in the player's hands: the drone's live picture (a small camera, a few times a second)
// over a strip with the mode, the battery and the height, drawn like an old LCD.
public static class Hand
{
    public static Vector3 ScreenPos = new(0, 0.0152f, 0.004f), ScreenRot = new(90, 180, 0);
    public static Vector2 ScreenSize = new(0.084f, 0.054f);
    public static float Hz = 15, Nits = 140, Strip = 0.26f;
    const int W = 320, H = 200, SW = 128, SH = 24;

    static Camera _cam;
    static RenderTexture _rt;
    static Texture2D _strip;
    static Color32[] _px;
    static Material _pipMat, _stripMat;
    static Transform _screen, _held;
    static IntPtr _heldPtr;
    static float _nextRender, _onAt, _pulse, _nextDraw;
    static string _drawn;

    static readonly Color32 Off = new(4, 6, 5, 255), Back = new(10, 22, 16, 255), Dim = new(40, 90, 60, 255),
        Lit = new(150, 245, 180, 255), Amber = new(255, 176, 40, 255), Red = new(255, 60, 40, 255);

    public static void Pulse() => _pulse = 1;

    public static void Clear()
    {
        if (_cam) Object.Destroy(_cam.gameObject);
        if (_rt) { _rt.Release(); Object.Destroy(_rt); }
        if (_strip) Object.Destroy(_strip);
        if (_pipMat) Object.Destroy(_pipMat);
        if (_stripMat) Object.Destroy(_stripMat);
        if (_screen) Object.Destroy(_screen.gameObject);
        _cam = null;
        _rt = null;
        _strip = null;
        _screen = null;
        _held = null;
        _heldPtr = IntPtr.Zero;
    }

    static Material Lcd(Texture tex, string name)
    {
        var shader = Shader.Find("HDRP/Unlit");
        if (!shader) return null;
        var m = new Material(shader) { name = name };
        m.SetTexture("_UnlitColorMap", tex);
        m.SetColor("_UnlitColor", Color.white);
        m.SetTexture("_EmissiveColorMap", tex);
        m.EnableKeyword("_EMISSIVE_COLOR_MAP");
        m.SetColor("_EmissiveColor", Color.white * Nits);
        m.SetFloat("_EmissiveExposureWeight", 1);
        return m;
    }

    static Transform Quad(string name, Transform parent, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (m) r.sharedMaterial = m;
        return go.transform;
    }

    // Finds the controller in the hands (a new copy each time it is drawn) and puts the screen on it.
    static bool Attach()
    {
        var live = LocalPlayer.Inventory.RightHandItem?.ItemObject;
        if (!live) return false;
        if (live.Pointer == _heldPtr && _screen) return true;
        _heldPtr = live.Pointer;
        Transform body = null;
        foreach (var t in live.GetComponentsInChildren<Transform>(true)) if (t.name == "ControllerModelA") { body = t; break; }
        if (!body) return false;
        _held = body;
        if (!_rt)
        {
            _rt = new RenderTexture(W, H, 24) { name = "DronesPip" };
            _rt.Create();
            _strip = new Texture2D(SW, SH, TextureFormat.RGBA32, false) { name = "DronesStrip", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            _px = new Color32[SW * SH];
            _pipMat = Lcd(_rt, "DronesPip");
            _stripMat = Lcd(_strip, "DronesStrip");
        }
        if (_screen) Object.Destroy(_screen.gameObject);
        _screen = new GameObject("DronesScreen").transform;
        _screen.gameObject.layer = body.gameObject.layer;
        _screen.SetParent(body, false);
        var pip = Quad("Pip", _screen, _pipMat);
        pip.localPosition = new Vector3(0, Strip / 2, 0);
        pip.localScale = new Vector3(1, 1 - Strip, 1);
        var strip = Quad("Strip", _screen, _stripMat);
        strip.localPosition = new Vector3(0, -(1 - Strip) / 2, 0);
        strip.localScale = new Vector3(1, Strip, 1);
        _onAt = Time.time;
        _drawn = null;
        Place();
        return true;
    }

    public static void Place()
    {
        if (!_screen) return;
        _screen.localPosition = ScreenPos;
        _screen.localRotation = Quaternion.Euler(ScreenRot);
        _screen.localScale = new Vector3(ScreenSize.x, ScreenSize.y, 1);
    }

    static Camera Cam()
    {
        if (_cam) return _cam;
        var main = Camera.main;
        if (!main) return null;
        var go = new GameObject("DronesPipCam");
        Object.DontDestroyOnLoad(go);
        _cam = go.AddComponent<Camera>();
        _cam.CopyFrom(main);
        var hd = go.AddComponent<HDAdditionalCameraData>();
        main.GetComponent<HDAdditionalCameraData>()?.CopyTo(hd);
        _cam.enabled = false;
        _cam.targetTexture = _rt;
        _cam.fieldOfView = 70;
        _cam.nearClipPlane = 0.05f;
        _cam.farClipPlane = 600;
        return _cam;
    }

    public static void Tick()
    {
        if (Pilot.Fpv != null || !Items.Holding || !LocalPlayer.IsInWorld)
        {
            if (!Items.Holding) { _heldPtr = IntPtr.Zero; _screen = null; }
            return;
        }
        if (!Attach()) return;
        Place();
        var d = Pilot.Target;
        var live = d != null && !d.Gone && d.CamPoint && Time.time - _onAt > 0.5f;
        if (live && Time.time >= _nextRender && Cam())
        {
            _nextRender = Time.time + 1 / Hz;
            _cam.transform.SetPositionAndRotation(d.CamPoint.position, d.CamRot);
            try { _cam.Render(); } catch (Exception e) { Core.Err(e); }
        }
        if (!live && _drawnPip) { Blank(); }
        _drawnPip = live;
        _pulse = Mathf.MoveTowards(_pulse, 0, Time.deltaTime * 3);
        Draw(d);
    }

    static bool _drawnPip = true;

    static void Blank()
    {
        var prev = RenderTexture.active;
        RenderTexture.active = _rt;
        GL.Clear(true, true, new Color(0.02f, 0.04f, 0.03f));
        RenderTexture.active = prev;
    }

    // ---------------------------------------------------------------- the strip

    static void Fill(int x, int y, int w, int h, Color32 c)
    {
        for (var j = Mathf.Max(0, y); j < Mathf.Min(SH, y + h); j++)
            for (var i = Mathf.Max(0, x); i < Mathf.Min(SW, x + w); i++)
                _px[j * SW + i] = c;
    }

    static void Icon(string name, int x, int y, int size, Color32 c)
    {
        var t = Legend.Icon(name);
        if (!t) return;
        for (var j = 0; j < size; j++)
            for (var i = 0; i < size; i++)
                if (t.GetPixelBilinear((i + 0.5f) / size, (j + 0.5f) / size).a > 0.45f) Fill(x + i, y + j, 1, 1, c);
    }

    static readonly string[] Digits =
    {
        "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001",
        "111100111001111", "111100111101111", "111001001001001", "111101111101111", "111101111001111",
    };

    static int Number(int n, int x, int y, int s, Color32 c)
    {
        foreach (var ch in Mathf.Clamp(n, 0, 999).ToString())
        {
            var g = Digits[ch - '0'];
            for (var r = 0; r < 5; r++)
                for (var k = 0; k < 3; k++)
                    if (g[r * 3 + k] == '1') Fill(x + k * s, y + (4 - r) * s, s, s, c);
            x += 4 * s;
        }
        return x;
    }

    static void Draw(Drone d)
    {
        if (Time.time < _nextDraw) return;
        _nextDraw = Time.time + 0.1f;
        var boot = Time.time - _onAt;
        var bat = d != null ? Mathf.RoundToInt(d.Battery * 100) : -1;
        var blink = d != null && d.Battery < 0.15f && Mathf.Repeat(Time.time, 1) < 0.5f;
        var flash = _pulse > 0.5f;
        var rec = d != null && d.Recording && Mathf.Repeat(Time.time, 1) < 0.6f;
        var state = boot < 0.5f ? "boot" + (int)(boot * 10) : d == null ? "none" + Fleet.CanLaunch : $"{d.Mode}{bat}{blink}{flash}{rec}{Mathf.RoundToInt(d.Altitude)}{d.Count}";
        if (state == _drawn) return;
        _drawn = state;
        Fill(0, 0, SW, SH, Back);
        if (boot < 0.5f) Fill(0, Mathf.RoundToInt(SH * (1 - boot / 0.5f)), SW, 2, Lit);
        else if (d == null) Icon("drone", 4, 2, 20, Fleet.CanLaunch ? Lit : Dim);
        else
        {
            Icon(Legend.Mode(d.Mode), 3, 2, 20, flash ? Amber : Lit);
            if (rec) Fill(26, 16, 4, 4, Red);
            // Battery: eight cells.
            var c = d.Battery < 0.15f ? Red : d.Battery < 0.35f ? Amber : Lit;
            var full = Mathf.CeilToInt(d.Battery * 8 - 0.01f);
            for (var i = 0; i < 8; i++) Fill(34 + i * 6, 13, 5, 7, i < full ? (blink ? Back : c) : Dim);
            Number(bat, 34, 3, 1, c);
            // Height in metres; then what it carries.
            var x = Number(Mathf.RoundToInt(d.Altitude), 90, 9, 2, Lit);
            Fill(x, 9, 1, 4, Dim);
            for (var i = 0; i < d.Count; i++) Fill(120 - i * 5, 3, 3, 3, Amber);
        }
        _strip.SetPixels32(_px);
        _strip.Apply(false);
    }
}
