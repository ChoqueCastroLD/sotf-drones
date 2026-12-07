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
        foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        foreach (var r in root.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(r);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return root;
    }
}
