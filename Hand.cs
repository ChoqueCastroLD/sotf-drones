using TheForest.Utils;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Drones;

// The controller's own screen, in the player's hands: a plain monochrome LCD like the one printed on the controller
// (dark segments on grey-green glass, the off ones faintly visible), but alive: the link, the height, a compass that
// points at the drone, the distance, and the battery and speed as stepped bars. Drawn pixel by pixel into one small
// texture: no second camera, so nothing else in the world is touched.
public static class Hand
{
    public static Vector3 ScreenPos = new(0, 0.0141f, -0.0019f), ScreenRot = new(90, 180, 0);
    public static Vector2 ScreenSize = new(0.0906f, 0.0484f);
    public static float Nits = 30;
    // SW x SH, square pixels. The controller's two round buttons sit over the bottom corners: nothing is drawn there.
    const int SW = 172, SH = 92, Corner = 20;

    static Texture2D _tex;
    static Color32[] _px;
    static Material _mat;
    static Transform _screen, _held;
    static IntPtr _heldPtr;
    static float _onAt, _pulse, _nextDraw;
    static float _bat = -1, _spd, _needle;

    // The glass, a segment that is off (just visible, as on a real LCD), and one that is on.
    static readonly Color32 Glass = new(150, 166, 146, 255), Ghost = new(132, 147, 129, 255), Ink = new(30, 38, 32, 255);

    public static void Pulse() => _pulse = 1;

    public static void Clear()
    {
        if (_tex) Object.Destroy(_tex);
        if (_mat) Object.Destroy(_mat);
        if (_screen) Object.Destroy(_screen.gameObject);
        _tex = null;
        _mat = null;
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
        if (!_tex)
        {
            _tex = new Texture2D(SW, SH, TextureFormat.RGBA32, false) { name = "DronesScreen", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            _px = new Color32[SW * SH];
            _mat = Lcd(_tex, "DronesScreen");
        }
        if (_screen) Object.Destroy(_screen.gameObject);
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "DronesScreen";
        Object.Destroy(go.GetComponent<Collider>());
        go.layer = body.gameObject.layer;
        var r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (_mat) r.sharedMaterial = _mat;
        _screen = go.transform;
        _screen.SetParent(body, false);
        _onAt = Time.time;
        _nextDraw = 0;
        _bat = -1;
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

    public static void Tick()
    {
        if (Pilot.Fpv != null || !Items.Holding || !LocalPlayer.IsInWorld)
        {
            if (!Items.Holding) { _heldPtr = IntPtr.Zero; _screen = null; }
            return;
        }
        if (!Attach()) return;
        Place();
        _pulse = Mathf.MoveTowards(_pulse, 0, Time.deltaTime * 3);
        Draw(Pilot.Target);
    }

    // ---------------------------------------------------------------- drawing

    static void Px(int x, int y, Color32 c)
    {
        if (x < 0 || x >= SW || y < 0 || y >= SH) return;
        if (y < Corner && (x < Corner || x >= SW - Corner)) return;
        _px[y * SW + x] = c;
    }

    static void Fill(int x, int y, int w, int h, Color32 c)
    {
        for (var j = y; j < y + h; j++)
            for (var i = x; i < x + w; i++) Px(i, j, c);
    }

    static void Icon(string name, int x, int y, int size, Color32 c)
    {
        var t = Legend.Icon(name);
        if (!t) return;
        for (var j = 0; j < size; j++)
            for (var i = 0; i < size; i++)
                if (t.GetPixelBilinear((i + 0.5f) / size, (j + 0.5f) / size).a > 0.45f) Px(x + i, y + j, c);
    }

    // A 3x5 LCD font: digits, the letters the screen uses, and a few marks.
    static readonly Dictionary<char, string> Glyphs = new()
    {
        ['0'] = "111101101101111", ['1'] = "010110010010111", ['2'] = "111001111100111", ['3'] = "111001111001111",
        ['4'] = "101101111001001", ['5'] = "111100111001111", ['6'] = "111100111101111", ['7'] = "111001001001001",
        ['8'] = "111101111101111", ['9'] = "111101111001111",
        ['A'] = "010101111101101", ['B'] = "110101110101110", ['C'] = "011100100100011", ['D'] = "110101101101110",
        ['E'] = "111100110100111", ['F'] = "111100110100100", ['G'] = "011100101101011", ['H'] = "101101111101101",
        ['I'] = "111010010010111", ['K'] = "101101110101101", ['L'] = "100100100100111", ['M'] = "101111111101101",
        ['N'] = "110101101101101", ['O'] = "010101101101010", ['P'] = "110101110100100", ['R'] = "110101110101101",
        ['S'] = "011100010001110", ['T'] = "111010010010010", ['U'] = "101101101101111", ['V'] = "101101101101010",
        ['W'] = "101101111111101", ['X'] = "101101010101101", ['Y'] = "101101010010010", ['%'] = "101001010100101",
        ['-'] = "000000111000000", ['/'] = "001001010100100", ['.'] = "000000000000010", [' '] = "000000000000000",
    };

    // Text at x, y (bottom left), s pixels a dot; returns where it ends. Right-aligned when right is set.
    static int Text(string text, int x, int y, int s, Color32 c, bool right = false)
    {
        if (right) x -= text.Length * 4 * s - s;
        foreach (var ch in text)
        {
            if (Glyphs.TryGetValue(ch, out var g))
                for (var r = 0; r < 5; r++)
                    for (var k = 0; k < 3; k++)
                        if (g[r * 3 + k] == '1') Fill(x + k * s, y + (4 - r) * s, s, s, c);
            x += 4 * s;
        }
        return x;
    }

    // Twenty times a second, a few thousand pixels: cheap, and smooth enough for the needle and the bars.
    static void Draw(Drone d)
    {
        if (Time.time < _nextDraw || _px == null) return;
        var dt = Mathf.Min(0.2f, Time.time - (_nextDraw - 0.05f));
        _nextDraw = Time.time + 0.05f;
        Array.Fill(_px, Glass);
        var boot = Time.time - _onAt;
        if (boot < 0.7f)
        {
            // Power on: every segment lit for a moment, then the ghosts, as a real LCD tests itself.
            Face(null, boot < 0.35f ? Ink : Ghost, 1);
            Apply();
            return;
        }
        Face(d, Ghost, dt);
        Apply();
    }

    static void Apply()
    {
        _tex.SetPixels32(_px);
        _tex.Apply(false);
    }

    // The whole face. With d null and all set, every segment in that colour (the power-on test).
    static void Face(Drone d, Color32 off, float dt)
    {
        var test = d == null && off.r == Ink.r;
        var me = LocalPlayer.Transform;
        var blink = Mathf.Repeat(Time.time, 1) < 0.5f;

        // Top: the link, ten segments; the mode beside it.
        var sig = d == null ? 0 : d.Broken ? 0 : Mathf.CeilToInt(d.Signal * 10);
        if (d != null && d.Signal < 0.35f && !blink) sig = 0;
        Fill(44, 84, 84, 1, test ? Ink : d != null ? Ink : off);
        for (var i = 0; i < 10; i++) Fill(46 + i * 8, 78, 6, 4, test || i < sig ? Ink : off);
        Text("SIG", 4, 80, 1, test || d != null ? Ink : off);
        var mode = d == null ? (Fleet.CanLaunch ? "READY" : "NO DRONE") : d.Broken ? "BROKEN" : ModeText(d.Mode);
        if (!(d != null && d.Broken && !blink)) Text(test ? "88888" : mode, SW - 4, 80, 1, Ink, true);

        // Middle: a compass whose needle points at the drone (up is where you look); height above, distance below.
        int cx = SW / 2, cy = 44, r = 17;
        for (var a = 0; a < 360; a += 6)
        {
            var big = a % 90 == 0;
            for (var k = big ? r - 3 : r - 1; k <= r; k++)
                Px(cx + Mathf.RoundToInt(Mathf.Sin(a * Mathf.Deg2Rad) * k), cy + Mathf.RoundToInt(Mathf.Cos(a * Mathf.Deg2Rad) * k), Ink);
        }
        var camYaw = Camera.main ? Camera.main.transform.eulerAngles.y : me.eulerAngles.y;
        var north = -camYaw * Mathf.Deg2Rad;
        Text("N", cx + Mathf.RoundToInt(Mathf.Sin(north) * (r + 6)) - 1, cy + Mathf.RoundToInt(Mathf.Cos(north) * (r + 6)) - 2, 1, Ink);
        float bearing = 0, far = 0;
        if (d != null)
        {
            var to = Core.Flat(d.Pos - me.position);
            far = to.magnitude;
            bearing = Mathf.DeltaAngle(0, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - camYaw);
        }
        _needle = Mathf.LerpAngle(_needle, bearing, 1 - Mathf.Exp(-12 * dt));
        var na = _needle * Mathf.Deg2Rad;
        if (test || (d != null && far > 1.5f))
        {
            for (var k = -4; k <= r - 4; k++)
            {
                var w = k > r - 9 ? (r - 4 - k) / 2 : 0;
                for (var j = -w; j <= w; j++)
                    Px(cx + Mathf.RoundToInt(Mathf.Sin(na) * k + Mathf.Cos(na) * j), cy + Mathf.RoundToInt(Mathf.Cos(na) * k - Mathf.Sin(na) * j), Ink);
            }
        }
        Fill(cx - 1, cy - 1, 3, 3, Ink);

        Text("ALT", cx - 22, 66, 1, Ink);
        Text(d == null ? (test ? "888" : "---") : Mathf.Clamp(Mathf.RoundToInt(d.Altitude), 0, 999).ToString(), cx + 22, 64, 2, Ink, true);
        var dist = d == null ? (test ? "888" : "---") : Mathf.Clamp(Mathf.RoundToInt(Vector3.Distance(d.Pos, me.position)), 0, 999).ToString();
        Text("M", Text(dist, cx - 14, 6, 2, Ink) + 1, 6, 1, Ink);

        // Left: the battery, eight steps growing like the printed ones; right: the speed. The values glide.
        var bat = d == null ? 0 : d.Battery;
        _bat = _bat < 0 ? bat : Mathf.MoveTowards(_bat, bat, dt * 2);
        var spd = d == null ? 0 : Mathf.Clamp01(d.Vel.magnitude / Drone.BoostSpeed);
        _spd = Mathf.MoveTowards(_spd, spd, dt * 3);
        var low = d != null && d.Battery < 0.15f;
        var batOn = test ? 8 : Mathf.CeilToInt(_bat * 8 - 0.01f);
        if (low && !blink) batOn = 0;
        var spdOn = test ? 8 : Mathf.CeilToInt(_spd * 8 - 0.01f);
        for (var i = 0; i < 8; i++)
        {
            var len = 10 + i * 3;
            var y = 24 + i * 6;
            Fill(4, y, len, 4, i < batOn ? Ink : off);
            Fill(SW - 4 - len, y, len, 4, i < spdOn ? Ink : off);
        }
        Text("PWR", 4, 72, 1, Ink);
        Text("SPD", SW - 4, 72, 1, Ink, true);
        Text(d == null ? (test ? "88%" : "--%") : Mathf.RoundToInt(d.Battery * 100) + "%", Corner + 2, 6, 1, Ink);
        Text(d == null ? (test ? "88" : "--") : Mathf.RoundToInt(d.Vel.magnitude * 3.6f) + "KMH", SW - Corner - 2, 6, 1, Ink, true);

        // What it carries (a pip each), and a blinking DMG when hurt.
        if (d != null)
        {
            for (var i = 0; i < d.Count; i++) Fill(cx + 24 + i * 5, 26, 3, 3, Ink);
            if (!d.Broken && d.Hp < 0.75f && blink) Text("DMG", cx - 34, 26, 1, Ink);
        }
        else if (test)
        {
            Fill(cx + 24, 26, 13, 3, Ink);
            Text("DMG", cx - 34, 26, 1, Ink);
        }
        if (d == null && !test) Icon("drone", cx - 8, cy - 8, 16, Fleet.CanLaunch ? Ink : off);
    }

    static string ModeText(Mode m) => m switch
    {
        Mode.Manual => "MANUAL", Mode.Hover => "HOVER", Mode.Follow => "FOLLOW", Mode.Orbit => "ORBIT", Mode.Bird => "BIRD",
        Mode.Return => "RETURN", Mode.Land => "LANDING", Mode.Landed => "LANDED", Mode.Broken => "BROKEN", _ => m.ToString().ToUpperInvariant(),
    };
}
