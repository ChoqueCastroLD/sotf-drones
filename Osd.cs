using Sons.Items.Core;
using SonsSdk;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Drones;

// What the pilot sees over the drone's picture: a thin frame, the mode, battery, signal, height, speed and distance,
// what hangs underneath and where it would land. Cuts in and out of the drone's eyes go through a burst of static.
public static class Osd
{
    static GameObject _root;
    static CanvasGroup _group;
    static RawImage _noise, _payloadIcon;
    static Texture2D _noiseTex;
    static TextMeshProUGUI _mode, _warn, _battery, _signal, _stats, _center, _payload;
    static Image _batteryFill, _armFill, _markerImg;
    static RectTransform _marker, _arm;
    static readonly Image[] _bars = new Image[4];
    static float _cut, _cutLen, _shake, _alpha;
    static bool _lost, _hud = true;
    static string _sig;
    // The numbers last written: the words are only rewritten when what they say changes.
    static int _warnAt, _pctAt, _countAt;
    static (int, int, int) _statsAt;
    public static Vector3 ShakeOffset;

    public static void Clear()
    {
        if (_root) Object.Destroy(_root);
        if (_noiseTex) Object.Destroy(_noiseTex);
        _root = null;
        _noiseTex = null;
        _hud = true;
        _cut = 0;
        _sig = null;
    }

    // Into or out of the drone: a burst of static, longer and with the words when the link was lost.
    public static void Cut(float seconds, bool lost = false)
    {
        _cut = _cutLen = seconds;
        _lost = lost;
    }

    public static void Shake(float k) => _shake = Mathf.Max(_shake, k);

    static TMP_FontAsset _font;
    static TMP_FontAsset Font => _font ??= GameResources.GetFont("RobotoCondensed-Regular SDF") ?? GameResources.GetFont("Roboto-Regular SDF") ?? TMP_Settings.defaultFontAsset;

    static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static Image Box(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
    {
        var img = Rect(name, parent, anchor, pos, size).gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    static TextMeshProUGUI Text(string name, Transform parent, Vector2 anchor, Vector2 pos, float size, TextAlignmentOptions align)
    {
        var t = Rect(name, parent, anchor, pos, new Vector2(600, size * 1.4f)).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = Font;
        t.fontSize = size;
        t.alignment = align;
        t.color = new Color(1, 1, 1, 0.92f);
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        t.outlineWidth = 0.12f;
        t.outlineColor = new Color32(0, 0, 0, 160);
        return t;
    }

    static readonly Color Line = new(1, 1, 1, 0.55f);

    static void Build()
    {
        _root = new GameObject("DronesOsd");
        Object.DontDestroyOnLoad(_root);
        var canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1;
        _group = _root.AddComponent<CanvasGroup>();
        _group.interactable = false;
        _group.blocksRaycasts = false;
        var t = _root.transform;

        // The frame: four corners and a small cross in the middle.
        const float fx = 820, fy = 430, arm = 46, w = 2.5f;
        foreach (var (sx, sy) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
        {
            var a = new Vector2(0.5f, 0.5f);
            Box("CornerH", t, a, new Vector2(sx * (fx - arm / 2), sy * fy), new Vector2(arm, w), Line);
            Box("CornerV", t, a, new Vector2(sx * fx, sy * (fy - arm / 2)), new Vector2(w, arm), Line);
        }
        var mid = new Vector2(0.5f, 0.5f);
        Box("CrossH", t, mid, Vector2.zero, new Vector2(26, 2), Line);
        Box("CrossV", t, mid, Vector2.zero, new Vector2(2, 26), Line);

        _mode = Text("Mode", t, new Vector2(0, 1), new Vector2(150, -120), 30, TextAlignmentOptions.TopLeft);
        _warn = Text("Warn", t, new Vector2(0, 1), new Vector2(150, -160), 26, TextAlignmentOptions.TopLeft);
        _warn.color = new Color(1, 0.25f, 0.2f, 1);
        _battery = Text("Battery", t, new Vector2(1, 1), new Vector2(-150, -120), 26, TextAlignmentOptions.TopRight);
        var bat = Box("BatteryBox", t, new Vector2(1, 1), new Vector2(-150, -158), new Vector2(120, 22), new Color(1, 1, 1, 0.6f)).rectTransform;
        Box("BatteryIn", bat, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(116, 18), new Color(0, 0, 0, 0.7f));
        Box("BatteryTip", t, new Vector2(1, 1), new Vector2(-144, -164), new Vector2(6, 10), new Color(1, 1, 1, 0.6f));
        _batteryFill = Box("BatteryFill", bat, new Vector2(0, 0.5f), new Vector2(3, 0), new Vector2(114, 16), Color.white);
        _signal = Text("Signal", t, new Vector2(1, 1), new Vector2(-300, -120), 26, TextAlignmentOptions.TopRight);
        _signal.text = "";
        for (var i = 0; i < 4; i++) _bars[i] = Box("Bar" + i, t, new Vector2(1, 1), new Vector2(-300 - (3 - i) * 12, -184), new Vector2(8, 8 + i * 7), Color.white);
        foreach (var b in _bars) b.rectTransform.pivot = new Vector2(1, 0);
        _stats = Text("Stats", t, new Vector2(0, 1), new Vector2(150, -205), 24, TextAlignmentOptions.TopLeft);
        _stats.lineSpacing = 6;
        _payloadIcon = Rect("PayloadIcon", t, new Vector2(0.5f, 0), new Vector2(-40, 112), new Vector2(56, 56)).gameObject.AddComponent<RawImage>();
        _payloadIcon.raycastTarget = false;
        _payload = Text("Payload", t, new Vector2(0.5f, 0), new Vector2(-4, 118), 30, TextAlignmentOptions.BottomLeft);
        _payload.rectTransform.pivot = new Vector2(0, 0);
        _arm = Box("Arm", t, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(160, 8), new Color(0, 0, 0, 0.55f)).rectTransform;
        _armFill = Box("ArmFill", _arm, new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, 8), new Color(1, 0.3f, 0.15f, 1));
        _center = Text("Center", t, new Vector2(0.5f, 0.5f), new Vector2(0, 110), 40, TextAlignmentOptions.Center);
        // Where a drop would land: a small diamond.
        _marker = Box("Marker", t, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 18), new Color(1, 0.75f, 0.2f, 0)).rectTransform;
        _marker.anchorMin = _marker.anchorMax = Vector2.zero;
        _marker.localRotation = Quaternion.Euler(0, 0, 45);
        _markerImg = _marker.GetComponent<Image>();
        _warnAt = _pctAt = _countAt = int.MinValue;
        _statsAt = (int.MinValue, 0, 0);
        Box("MarkerIn", _marker, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12), new Color(0, 0, 0, 0.6f));

        _noiseTex = new Texture2D(192, 108, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "DronesNoise" };
        var px = new Color32[192 * 108];
        var rnd = new System.Random(7);
        for (var i = 0; i < px.Length; i++)
        {
            var v = (byte)(rnd.Next(0, 256) * (0.6f + 0.4f * Mathf.Sin(i / 192 * 0.9f)));
            px[i] = new Color32(v, v, v, 255);
        }
        _noiseTex.SetPixels32(px);
        _noiseTex.Apply(false, true);
        var n = Rect("Noise", t, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        n.anchorMin = Vector2.zero;
        n.anchorMax = Vector2.one;
        n.sizeDelta = Vector2.zero;
        _noise = n.gameObject.AddComponent<RawImage>();
        _noise.texture = _noiseTex;
        _noise.raycastTarget = false;
        _noise.transform.SetSiblingIndex(0);
    }

    public static void Tick()
    {
        var d = Pilot.Fpv;
        var dt = Time.unscaledDeltaTime;
        _cut = Mathf.Max(0, _cut - dt);
        _shake = Mathf.MoveTowards(_shake, 0, dt * 3);
        ShakeOffset = _shake > 0 ? UnityEngine.Random.insideUnitSphere * 0.04f * _shake : Vector3.zero;
        var want = d != null;
        if (!want && _cut <= 0) { if (_root && _root.activeSelf) _root.SetActive(false); return; }
        if (!_root) Build();
        if (!_root.activeSelf) _root.SetActive(true);
        _alpha = want ? Mathf.MoveTowards(_alpha, 1, dt * 4) : 0;

        // Static: the cut, a weak link, a knock.
        var cut = _cutLen > 0 ? _cut / _cutLen : 0;
        var weak = d != null ? Mathf.Clamp01((0.35f - d.Signal) / 0.35f) * 0.75f : 0;
        var noise = Mathf.Max(cut * cut * (want || _lost ? 1 : 0.6f), Mathf.Max(weak, _shake * 0.35f));
        if (!want) noise = Mathf.Max(noise, cut * 0.85f);
        _noise.enabled = noise > 0.01f;
        if (_noise.enabled)
        {
            var dark = want ? 0.2f + 0.8f * (1 - cut) : 0.4f;
            _noise.color = new Color(dark, dark, dark, noise);
            _noise.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, 1, 1);
        }
        var hud = want ? _alpha : 0;
        if (hud > 0.01f != _hud)
        {
            _hud = hud > 0.01f;
            var root = _root.transform;
            for (var i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c != _noise.transform && c != _center.transform) c.gameObject.SetActive(_hud);
            }
        }
        _group.alpha = 1;
        if (d == null)
        {
            _center.gameObject.SetActive(_lost);
            _center.text = Lang.T(Lang.SignalLost);
            _center.alpha = Mathf.Clamp01(cut * 2);
            return;
        }
        _center.gameObject.SetActive(true);

        var mode = ModeName(d.Mode);
        if (mode != _sig) { _sig = mode; _mode.text = mode; }
        // Hurt: a red warning that blinks faster the closer it is to falling out of the sky.
        var warn = d.Hp < 0.75f && Mathf.Repeat(Time.time * (d.Hp < 0.35f ? 2.5f : 1), 1) < 0.6f ? Mathf.RoundToInt(d.Hp * 100) : -1;
        if (warn != _warnAt) { _warnAt = warn; _warn.text = warn >= 0 ? "▲ " + Lang.T(Lang.Damaged) + $"  {warn}%" : ""; }
        var pct = Mathf.RoundToInt(d.Battery * 100);
        if (pct != _pctAt) { _pctAt = pct; _battery.text = pct + "%"; }
        var low = d.Battery < 0.15f;
        _batteryFill.rectTransform.sizeDelta = new Vector2(114 * d.Battery, 16);
        _batteryFill.color = low ? new Color(1, 0.2f, 0.15f) : d.Battery < 0.35f ? new Color(1, 0.75f, 0.2f) : new Color(0.85f, 1, 0.85f);
        var bars = Mathf.CeilToInt(d.Signal * 4);
        for (var i = 0; i < 4; i++) _bars[i].color = i < bars ? new Color(1, 1, 1, 0.9f) : new Color(1, 1, 1, 0.2f);
        var me = TheForest.Utils.LocalPlayer.Transform;
        var dist = me ? Vector3.Distance(me.position, d.Pos) : 0;
        float alt = d.Altitude, spd = d.Vel.magnitude * 3.6f;
        var stats = (Shown(alt), Shown(spd), Shown(dist));
        if (stats != _statsAt) { _statsAt = stats; _stats.text = $"ALT  {alt:0} m\nSPD  {spd:0} km/h\nDST  {dist:0} m"; }
        var arming = Pilot.Arming;
        var center = arming > 0 ? Lang.T(Lang.Detonate) : low && Mathf.Repeat(Time.time, 1) < 0.6f ? Lang.T(Lang.LowBattery) : "";
        if (_center.text != center) _center.text = center;
        _center.alpha = 1;

        var loaded = d.Count > 0 && d.Load != 0;
        _payloadIcon.gameObject.SetActive(loaded);
        _payload.gameObject.SetActive(loaded);
        if (loaded)
        {
            var icon = ItemDatabaseManager.ItemById(d.Load)?._uiData?._icon;
            if (_payloadIcon.texture != icon) _payloadIcon.texture = icon;
            if (d.Count != _countAt) { _countAt = d.Count; _payload.text = "×" + d.Count; }
        }
        _arm.gameObject.SetActive(arming > 0);
        _armFill.rectTransform.sizeDelta = new Vector2(160 * arming, 8);
        Marker(d, loaded);
    }

    // A number as "{x:0}" writes it (halves away from zero; a small negative shows "-0").
    static int Shown(float x) => (int)System.Math.Round(x, System.MidpointRounding.AwayFromZero) * 2 + (x < 0 ? 1 : 0);

    // Where something let go now would land: it keeps the drone's speed and falls to the ground under it.
    static void Marker(Drone d, bool loaded)
    {
        var img = _markerImg;
        var cam = Pilot.FpvCam;
        if (!loaded || !cam) { img.color = Color.clear; _marker.GetChild(0).gameObject.SetActive(false); return; }
        var p = d.Belly;
        var v = d.Vel;
        var h = p.y - d.Ground;
        var g = Payload.Gravity;
        var t = (v.y + Mathf.Sqrt(Mathf.Max(0, v.y * v.y + 2 * g * Mathf.Max(0, h)))) / g;
        var at = new Vector3(p.x + v.x * t, d.Ground, p.z + v.z * t);
        var s = cam.WorldToViewportPoint(at);
        var on = s.z > 0 && s.x > 0 && s.x < 1 && s.y > 0 && s.y < 1;
        _marker.GetChild(0).gameObject.SetActive(on);
        img.color = on ? new Color(1, 0.75f, 0.2f, 0.95f) : Color.clear;
        if (on) _marker.anchoredPosition = new Vector2(s.x * 1080f * cam.aspect, s.y * 1080f);
    }

    public static string ModeName(Mode m) => m switch
    {
        Mode.Hover => Lang.T(Lang.Hover),
        Mode.Follow => Lang.T(Lang.Follow),
        Mode.Orbit => Lang.T(Lang.Orbit),
        Mode.Bird => Lang.T(Lang.Bird),
        Mode.Return => Lang.T(Lang.Return),
        Mode.Broken => Lang.T(Lang.Broken),
        Mode.Manual => Lang.T(Lang.Manual),
        _ => Lang.T(Lang.Landed),
    };
}
