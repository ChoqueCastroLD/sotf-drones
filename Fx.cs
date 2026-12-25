using RedLoader;
using Sons.Gui.Input;
using Sons.Items.Core;
using SonsSdk;
using TheForest.Utils;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Drones;

// What you see and hear: the one prompt, the rotors, knocks and clicks. All sounds are the game's own.
public static class Fx
{
    public const string Hum = "event:/SotF Events/Ambient/Birds/Humminbirds/hummingbird_hoverLoop";
    public const string Fan = "event:/SotF Events/props/6Fan_Fast";
    static string _impact, _click;
    static bool _searched;

    public static void Clear() { }

    static bool Studio(out FMOD_StudioSystem fm) => FMOD_StudioSystem.TryGetInstance(out fm, false) && fm;

    static void Sounds()
    {
        if (_searched) return;
        _searched = true;
        try
        {
            var def = Resources.FindObjectsOfTypeAll<Sons.Gameplay.GolfCartControllerDefinition>().FirstOrDefault();
            if (def) _impact = def.ImpactGeneralEvent;
        }
        catch (Exception e) { Core.Err(e); }
        _click = "event:/SotF Events/UI/UI_Inventory_Click";
    }

    static void Shot(string path, Vector3 at, float volume = 1, float pitch = 1)
    {
        if (string.IsNullOrEmpty(path) || !Studio(out var fm)) return;
        try
        {
            var e = fm.PlayOneShot(path, at, null);
            if (!e.isValid()) return;
            e.setVolume(volume);
            e.setPitch(pitch);
        }
        catch (Exception x) { Core.Err(x); }
    }

    // A looping sound kept alive while it is wanted, moved to where it is heard.
    public static void Loop(ref FMOD.Studio.EventInstance e, string path, Vector3 at, float volume, float pitch)
    {
        try
        {
            if (!e.isValid())
            {
                if (volume <= 0.001f || !Studio(out var fm)) return;
                e = fm.GetEvent(path);
                if (!e.isValid()) return;
                e.start();
            }
            e.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(at));
            e.setVolume(volume);
            e.setPitch(pitch);
        }
        catch (Exception x) { Core.Err(x); }
    }

    public static void Stop(ref FMOD.Studio.EventInstance e)
    {
        try
        {
            if (!e.isValid()) return;
            e.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            e.release();
        }
        catch (Exception x) { Core.Err(x); }
        e = default;
    }

    // A knock against the world, louder and lower the harder it hit; the pilot's view shakes with it.
    public static void Bump(Vector3 at, float k)
    {
        Sounds();
        Shot(_impact, at, 0.25f + k * 0.7f, 1.9f - k * 0.6f);
    }

    public static void Click(Vector3 at, float pitch = 1)
    {
        Sounds();
        Shot(_impact, at, 0.18f, 2.4f * pitch);
    }

    public static void UiClick()
    {
        Sounds();
        if (LocalPlayer.Transform) Shot(_click, LocalPlayer.Transform.position, 0.6f);
    }

    static Texture Icon(int item) => item > 0 ? ItemDatabaseManager.ItemById(item)?._uiData?._icon : null;

    // The game's own key prompt, with an icon and a word. text null hides it.
    public static void Prompt(ref Transform ui, Vector3 at, int item, Texture tex, string text)
    {
        var show = text != null;
        if (!ui)
        {
            if (!show) return;
            ui = SonsUiTools.CreateLinkUi(null, "screen.take", 4.5f, true);
        }
        if (show)
        {
            var l = ui.GetComponent<LinkUiElement>();
            var icon = tex ? tex : Icon(item);
            if (l._texture != icon || l._text != text)
            {
                ui.gameObject.SetActive(false);
                l.SetApplyTexture(icon);
                if (icon) l.SetTexture(icon);
                l._applyText = true;
                l.SetText(text);
            }
            ui.position = at;
        }
        if (ui.gameObject.activeSelf != show) ui.gameObject.SetActive(show);
    }

    // An item as it lies on the ground, without its colliders: what hangs under a drone, what falls from it.
    public static Transform Model(int id, float scale, Transform parent)
    {
        var root = new GameObject("DronesItem" + id).transform;
        if (parent) root.SetParent(parent, false);
        else Object.DontDestroyOnLoad(root.gameObject);
        var pickup = ItemTools.GetPickupPrefab(id)?.GetComponent<Sons.Gameplay.PickUp>();
        if (pickup && pickup._itemRenderable)
        {
            var go = Object.Instantiate(pickup._itemRenderable.gameObject, root);
            go.SetActive(true);
            go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
        root.localScale = Vector3.one * scale;
        Strip(root);
        // The game loads an item's model on its own, a moment later when it is not in memory yet, and gives it its
        // colliders then: stripped again once it is there. (Left on, they hung under the drone as something solid: a
        // raft it sat on ran into them.)
        if (!root.GetComponentInChildren<Renderer>(true)) Loaded(root).RunCoro();
        return root;
    }

    static void Strip(Transform root)
    {
        foreach (var c in root.GetComponentsInChildren<Collider>(true)) { c.enabled = false; Object.Destroy(c); }
        foreach (var r in root.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(r);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static System.Collections.IEnumerator Loaded(Transform root)
    {
        for (var t = 0f; t < 15 && root; t += Time.unscaledDeltaTime)
        {
            yield return null;
            if (!root || !root.GetComponentInChildren<Renderer>(true)) continue;
            Strip(root);
            yield return null;
            if (root) Strip(root);
            yield break;
        }
    }

    // ---------------------------------------------------------------- the game's own smoke, sparks and blast

    public const int Smoke = 1, Sparks = 2;
    // A wreck's smoke: puffs a second, their size, how fast they leave it, how they float up (the campfire's own pull
    // is strong; a small negative share of it lifts), how long they last, how dark (0 black) and how thick.
    public static float SmokeRate = 24, SmokeSize = 8, SmokeRise = 0.5f, SmokeLift = -0.05f, SmokeLife = 6, SmokeGray = 0.06f, SmokeAlpha = 1.8f;
    static GameObject _smokeFx, _sparksFx, _blastFx;
    static Material _smokeMat;
    static bool _found;
    public static float BlastScale = 0.45f, BlastRadius = 0.35f;

    // Looked up once a game is loaded, so a crash never waits on a search.
    public static void Preload()
    {
        if (_found) return;
        _found = true;
        try
        {
            var g = ItemDatabaseManager.ItemById(382)?._ammoProperties?.ProjectileInfo?.impactObject;
            var bomb = g ? g.GetComponentInChildren<global::Bomb>(true) : null;
            _blastFx = bomb ? bomb.Explosion : null;
            // The campfire's smoke makes a thin rising plume; the grenade's lingering cloud is the fallback.
            foreach (var ps in Resources.FindObjectsOfTypeAll<ParticleSystem>())
            {
                if (!ps || ps.gameObject.scene.IsValid()) continue;
                if (ps.name == "ElectricalSparks" && !_sparksFx) _sparksFx = ps.gameObject;
                if (ps.name == "SmokeParticle" && ps.transform.root.name == "FireSphereParticles" && !_smokeFx) _smokeFx = ps.gameObject;
            }
            if (!_smokeFx && _blastFx)
                foreach (var ps in _blastFx.GetComponentsInChildren<ParticleSystem>(true))
                    if (ps.name == "GrenadeExplosionSmokeLinger") { _smokeFx = ps.gameObject; break; }
            // (Its own material is a faint wisp meant for many puffs together, and fades out up close: made dark and thick.)
            var mat = _smokeFx ? _smokeFx.GetComponent<ParticleSystemRenderer>()?.sharedMaterial : null;
            if (mat)
            {
                _smokeMat = new Material(mat) { name = "DroneSmoke" };
                _smokeMat.SetFloat("_MultiplyAlpha", SmokeAlpha);
                _smokeMat.SetColor("_BaseColor", new Color(SmokeGray, SmokeGray, SmokeGray, 1));
                _smokeMat.SetFloat("_FadeStart", 1);
                _smokeMat.SetFloat("_InverseFade", 1);
            }
            Core.Log($"fx smoke={(_smokeFx ? _smokeFx.transform.root.name : "none")} sparks={(bool)_sparksFx} blast={(bool)_blastFx}");
        }
        catch (Exception e) { Core.Err(e); }
    }

    // A running effect on a drone while it is wanted; let go of (it fades out on its own) when not.
    // (amount: how much smoke, 1 for a wreck; changed on the running one only when it changes.)
    public static void Attach(ref Transform fx, int kind, Transform parent, bool want, float amount = 1)
    {
        if (!want)
        {
            if (!fx) return;
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Object.Destroy(fx.gameObject, 6);
            fx = null;
            return;
        }
        if (fx || !parent) return;
        var src = kind == Smoke ? _smokeFx : _sparksFx;
        if (!src) return;
        try
        {
            var go = Object.Instantiate(src, parent);
            go.name = kind == Smoke ? "DroneSmoke" : "DroneSparks";
            go.transform.localPosition = new Vector3(0, 0.08f, 0);
            go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            // (A small scale also shrinks where the puffs start: they come out of the drone, not round it; the size makes up for it.)
            go.transform.localScale = Vector3.one * (kind == Smoke ? 0.1f : 0.6f);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.loop = true;
                // Smoke trails behind as it flies rather than riding along.
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                if (kind == Smoke)
                {
                    main.startSizeMultiplier = SmokeSize;
                    main.startSpeedMultiplier = SmokeRise;
                    main.startLifetimeMultiplier = SmokeLife;
                    main.gravityModifierMultiplier = SmokeLift;
                    // (Its cap is for a campfire's few puffs: a thick plume would stop at it and leave the drone bare.)
                    main.maxParticles = 600;
                    if (_smokeMat) ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = _smokeMat;
                }
                ps.Play(true);
            }
            go.SetActive(true);
            fx = go.transform;
            if (kind == Smoke) Amount(fx, amount);
        }
        catch (Exception e) { Core.Err(e); }
    }

    // How thick a running smoke is (a hurt drone's thin trail, a wreck's plume).
    public static void Amount(Transform fx, float amount)
    {
        if (!fx) return;
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            var em = ps.emission;
            em.enabled = true;
            // (Its own rate is a curve the multiplier cannot lift from nothing: set outright.)
            em.rateOverTime = new ParticleSystem.MinMaxCurve(SmokeRate * amount);
        }
    }

    // A drone going up: the grenade's own blast, small. Only the drone's owner deals the damage.
    public static void Blast(Vector3 at, bool hurts)
    {
        if (!_blastFx) return;
        try
        {
            var go = Object.Instantiate(_blastFx, at, Quaternion.identity);
            go.transform.localScale = Vector3.one * BlastScale;
            if (go.GetComponent<Explode>() is { } ex)
            {
                ex._radius *= BlastRadius;
                ex._explosiveForceMultiplier *= 0.4f;
                if (!hurts) ex.enabled = false;
            }
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.startSizeMultiplier *= BlastScale;
            }
            go.SetActive(true);
        }
        catch (Exception e) { Core.Err(e); }
    }
}
