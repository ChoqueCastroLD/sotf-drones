using Sons.Items.Core;
using TheForest.Items.Inventory;
using TheForest.Utils;
using UnityEngine;

namespace Drones;

// The drones and the controller Endnight left on the island: three drones and a controller at a camp in the west,
// one more drone in a flat in Bunker F. Look at one and press E to take it. The host decides who gets each one (the
// first to ask), everyone sees it gone, and the world save remembers it.
public static class Props
{
    public class Prop
    {
        public string Key;
        public int Item;
        public Transform T;
        public Vector3 At;
    }

    public static readonly List<Prop> All = new();
    // Taken ones, by where they stood. The host saves them; guests hear them from the host.
    public static readonly HashSet<string> Taken = new();
    // (They sit still: a few metres around them is all that needs looking at.)
    const float Near = 6;

    public static string Key(Vector3 at) => $"{Mathf.RoundToInt(at.x * 10)},{Mathf.RoundToInt(at.y * 10)},{Mathf.RoundToInt(at.z * 10)}";

    // Once, when the world is in (every scene with a prop, bunkers too, is loaded by then).
    public static void Scan()
    {
        All.Clear();
        foreach (var t in Candidates())
        {
            if (!t) continue;
            int item;
            if (t.name == "DroneModel" && t.childCount == 1 && t.GetChild(0).name == "DroneModel") item = Items.DroneId;
            else if (t.name == "ControllerModel" && t.childCount > 0 && !t.parent) item = Items.CtrlId;
            else continue;
            var scene = t.gameObject.scene;
            if (!scene.IsValid() || scene.name == "DontDestroyOnLoad") continue;
            All.Add(new Prop { Key = Key(t.position), Item = item, T = t, At = t.position + Vector3.up * 0.08f });
        }
        Core.Log($"{All.Count} drone props on the island");
        foreach (var p in All) if (Taken.Contains(p.Key)) Hide(p);
    }

    // Endnight's drone props are scene roots (story spots) or sit at a known spot in a bunker; looking only there
    // skips a walk over the game's ~600k transforms (2+ s at load).
    public static IEnumerable<Transform> Candidates()
    {
        for (var i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (var go in scene.GetRootGameObjects())
            {
                var t = go.transform;
                var name = t.name;
                if (name is "DroneModel" or "ControllerModel") yield return t;
                else if (name == "BunkerFInternal-Local" && t.Find("LAYOUT/TechApartment/DroneModel") is { } bunker) yield return bunker;
            }
        }
    }

    public static void Clear()
    {
        All.Clear();
        Taken.Clear();
    }

    public static void Load(List<string> taken)
    {
        Taken.Clear();
        if (taken != null) foreach (var k in taken) Taken.Add(k);
    }

    // The story spot turns its props on and off with distance: shrunk away, it stays gone.
    static void Hide(Prop p)
    {
        if (p.T) p.T.localScale = Vector3.zero;
    }

    // The closest one in front of the eyes, within reach, that this player can carry.
    public static Prop Looked(Transform cam, float reach, ref float best)
    {
        Prop found = null;
        var inv = LocalPlayer.Inventory;
        if (!inv) return null;
        foreach (var p in All)
        {
            if ((p.At - cam.position).sqrMagnitude > Near * Near || Taken.Contains(p.Key) || !p.T || !p.T.gameObject.activeInHierarchy) continue;
            var to = p.At - cam.position;
            var along = Vector3.Dot(to, cam.forward);
            if (along < 0.2f || along > reach) continue;
            var off = (to - cam.forward * along).magnitude;
            if (off >= best || !Fits(inv, p.Item)) continue;
            best = off;
            found = p;
        }
        return found;
    }

    static bool Fits(PlayerInventory inv, int item)
    {
        var max = ItemDatabaseManager.ItemById(item)?._maxAmount ?? 1;
        return inv.AmountOf(item) < Mathf.Max(1, max);
    }

    // Host: the first to ask gets it; everyone else only sees it go.
    public static bool Take(string key)
    {
        if (!Taken.Add(key)) return false;
        foreach (var p in All) if (p.Key == key) Hide(p);
        return true;
    }

    // Heard from the host (or decided here): gone for everyone, in the hands of the one who took it.
    public static void Gone(string key, bool mine)
    {
        Taken.Add(key);
        Prop prop = null;
        foreach (var p in All)
            if (p.Key == key) { prop = p; Hide(p); }
        if (!mine) return;
        var inv = LocalPlayer.Inventory;
        var item = prop?.Item ?? Items.DroneId;
        if (!inv) return;
        if (!inv.AddItem(item, 1, true, false, null)) inv.DropFakeItem(item, 1);
        Fx.Click(prop != null ? prop.At : LocalPlayer.Transform.position, 1);
    }
}
