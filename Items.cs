using Endnight.Rendering;
using HarmonyLib;
using Sons.Crafting;
using Sons.Inventory;
using Sons.Items.Core;
using Sons.Player;
using SonsSdk;
using TheForest.Items.Inventory;
using TheForest.Utils;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Drones;

// The two items: the drone (carried in the backpack, launched from the controller) and its controller, held in both
// hands like the binoculars. Both look like the drone and controller props Endnight left in the world.
public static class Items
{
    public const int DroneId = 7480, CtrlId = 7481;
    public const int Binoculars = 341, CircuitBoard = 416, Wire = 418, Tape = 419, Batteries = 527, Stick = 392, Club = 477;
    const string Container = "DronesModel", Hitbox = "DronesHitbox";

    // The controller in the hands: where it sits under the binoculars' renderable, so its screen faces the eyes.
    // Held up facing the eyes: fingers over the top edge behind it, thumbs on its face by the sticks.
    public static Vector3 HeldPos = new(0, -0.01f, 0.03f), HeldRot = new(130, 180, 0);
    public static float HeldScale = 1;
    // Beside the club, on the gravel above the tool rack: in view as soon as the backpack opens, and clear of the shovel.
    public static Vector3 DroneSlot = new(-0.04f, 0, 0.86f), CtrlSlot = new(-0.26f, 0, 0.73f);
    public static float DroneInvScale = 0.5f, CtrlInvScale = 0.85f;

    static Transform _store;
    static readonly List<UnityEngine.Events.UnityEventBase> Pinned = new();

    public static Transform DroneTemplate, CtrlTemplate;

    public static bool Holding => LocalPlayer.Inventory && LocalPlayer.Inventory.RightHandItem?._itemID == CtrlId;

    public static void Register()
    {
        if (!ItemDatabaseManager._instance || ItemTools.IsItemRegistered(DroneId)) return;
        _store = new GameObject("DronesPrefabs").transform;
        _store.gameObject.SetActive(false);
        Object.DontDestroyOnLoad(_store.gameObject);
        var en = Lang.English;

        var drone = ItemTools.CreateAndRegisterItem(DroneId, "Drone", 2, Assets.Tex("drone"), en[Lang.DroneDesc]);
        drone._uiData._outlineIcon = drone._uiData._icon;
        drone._uiData._titlePlural = en[Lang.DroneTitle];
        drone._type &= ~(Sons.Items.Core.Types.CraftingMaterial | Sons.Items.Core.Types.Droppable);

        var src = ItemDatabaseManager.ItemById(Binoculars);
        var ctrl = Object.Instantiate(src);
        ctrl.name = "DroneControllerItemData";
        ctrl._id = CtrlId;
        ctrl._name = "DroneController";
        ctrl._editorName = en[Lang.CtrlTitle];
        ctrl._maxAmount = 1;
        ctrl._type &= ~Sons.Items.Core.Types.Droppable;
        ctrl._uiData._itemId = CtrlId;
        ctrl._uiData._translationKey = null;
        ctrl._uiData._icon = ctrl._uiData._outlineIcon = Assets.Tex("controller");
        var held = Object.Instantiate(src._heldPrefab, _store);
        held.name = "DroneControllerHeld";
        held.GetComponent<HeldItemIdentifier>()._itemId = CtrlId;
        foreach (var c in held.GetComponentsInChildren<Sons.Gameplay.BinocularsItemController>(true)) Object.DestroyImmediate(c);
        foreach (var r in held.GetComponentsInChildren<ItemRenderable>(true))
        {
            var t = r.transform;
            Object.DestroyImmediate(r);
            var box = new GameObject(Container).transform;
            box.SetParent(t, false);
            box.gameObject.layer = t.gameObject.layer;
        }
        ctrl._heldPrefab = held;
        ItemTools.RegisterItem(ctrl);
        Name();
    }

    static void Name()
    {
        var lang = Lang.Current;
        foreach (var (id, title, text) in new[] { (DroneId, lang[Lang.DroneTitle], lang[Lang.DroneDesc]), (CtrlId, lang[Lang.CtrlTitle], lang[Lang.CtrlDesc]) })
        {
            var ui = ItemDatabaseManager.ItemById(id)?._uiData;
            if (ui == null) continue;
            ui._title = ui._titlePlural = title;
            ui._description = text;
            foreach (var (key, value) in new[] { ("", title), ("_PLURAL", title), ("_DESC", text) }) LocalizationTools.ItemsTable.AddEntry($"I_{id}{key}", value);
        }
    }

    // The world is loaded: the props are there to copy, the player's inventory too.
    public static void Init()
    {
        Register();
        if (!Capture()) Core.Log("drone props not found: the items stay invisible");
        Name();
        if (!LocalPlayer.Inventory) return;
        Props(LocalPlayer.Inventory.InventoryProps);
        Dress(ItemDatabaseManager.ItemById(CtrlId)._heldPrefab, CtrlTemplate, Vector3.zero, Quaternion.identity, 1, false);
        Place();
        Group(DroneId, DroneTemplate, DroneSlot, DroneInvScale, Quaternion.Euler(0, 165, 0));
        Group(CtrlId, CtrlTemplate, CtrlSlot, CtrlInvScale, Quaternion.Euler(0, 205, 0));
        _recipesAt = 0;
        _recipeTries = 0;
        TryRecipes();
    }

    // The controller's pose in the hands (tunable while it is held).
    public static void Place()
    {
        foreach (var t in ItemDatabaseManager.ItemById(CtrlId)._heldPrefab.GetComponentsInChildren<Transform>(true))
            if (t.name == Container) { t.SetLocalPositionAndRotation(HeldPos, Quaternion.Euler(HeldRot)); t.localScale = Vector3.one * HeldScale; }
        if (Holding && LocalPlayer.Inventory.RightHandItem?.ItemObject is { } live)
            foreach (var t in live.GetComponentsInChildren<Transform>(true))
                if (t.name == Container) { t.SetLocalPositionAndRotation(HeldPos, Quaternion.Euler(HeldRot)); t.localScale = Vector3.one * HeldScale; }
    }

    // The props Endnight left on the island: a drone (open) and a controller with its little screen.
    static bool Capture()
    {
        if (DroneTemplate && CtrlTemplate && DroneTemplate.GetComponentInChildren<MeshFilter>(true)?.sharedMesh) return true;
        Transform drone = null, ctrl = null;
        foreach (var t in global::Drones.Props.Candidates())
        {
            if (!t) continue;
            if (!drone && t.name == "DroneModel" && !t.GetComponent<MeshFilter>() && t.childCount > 0) drone = t;
            else if (!ctrl && t.name == "ControllerModel" && t.childCount > 0) ctrl = t;
            if (drone && ctrl) break;
        }
        if (!drone || !ctrl) return false;
        if (DroneTemplate) Object.Destroy(DroneTemplate.gameObject);
        if (CtrlTemplate) Object.Destroy(CtrlTemplate.gameObject);
        DroneTemplate = Copy(drone, _store);
        CtrlTemplate = Copy(ctrl, _store);
        DroneTemplate.name = "DroneTemplate";
        CtrlTemplate.name = "ControllerTemplate";
        return true;
    }

    // The visible parts of a prop, with their hierarchy (the drone's arms and propellers move).
    public static Transform Copy(Transform src, Transform parent)
    {
        var go = new GameObject(src.name);
        var t = go.transform;
        t.SetParent(parent, false);
        t.SetLocalPositionAndRotation(parent == _store ? Vector3.zero : src.localPosition, parent == _store ? Quaternion.identity : src.localRotation);
        t.localScale = parent == _store ? Vector3.one : src.localScale;
        if (src.GetComponent<MeshFilter>() is { } mf && src.GetComponent<MeshRenderer>() is { } mr && mf.sharedMesh)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
        }
        for (var i = 0; i < src.childCount; i++) Copy(src.GetChild(i), t);
        return t;
    }

    public static Transform Instance(Transform template, Transform parent, int layer)
    {
        var t = Object.Instantiate(template.gameObject, parent).transform;
        t.name = template.name.Replace("Template", "");
        foreach (var x in t.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = layer;
        t.gameObject.SetActive(true);
        return t;
    }

    // Puts a copy of a model in every container of a prefab or layout (replacing what was there).
    static void Dress(Transform root, Transform template, Vector3 pos, Quaternion rot, float scale, bool hitbox)
    {
        if (!root || !template) return;
        foreach (var box in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == Container).ToArray())
        {
            for (var i = box.childCount - 1; i >= 0; i--) Object.DestroyImmediate(box.GetChild(i).gameObject);
            var m = Instance(template, box, box.gameObject.layer);
            m.localPosition = pos;
            // Lying flat on the mat, whatever way the club's renderable is turned.
            m.rotation = Quaternion.Euler(0, Frame(root).eulerAngles.y, 0) * rot;
            m.localScale = Vector3.one * scale;
            foreach (var r in m.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (hitbox) Fit(root);
    }

    static Transform Frame(Transform t)
    {
        var inv = t.GetComponentInParent<InventoryLayoutItemGroup>(true);
        if (inv && inv.transform.parent) return inv.transform.parent;
        var craft = t.GetComponentInParent<CraftingResultLayoutItemGroup>(true);
        return craft && craft.transform.parent ? craft.transform.parent : t;
    }

    // The game only answers the mouse through the club's own colliders (they carry its mouse proxy, and the backpack
    // turns them on near the cursor): the first box is fitted around our model, the rest shrunk to nothing. Without
    // this the drone and controller took clicks where the club lies, and between them and their neighbours.
    static void Fit(Transform hitbox)
    {
        var keep = hitbox.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Container);
        if (!keep) return;
        BoxCollider main = null;
        foreach (var c in hitbox.GetComponentsInChildren<Collider>(true))
        {
            if (c.transform.IsChildOf(keep)) { Object.Destroy(c); continue; }
            if (!main && c.TryCast<BoxCollider>() is { } first) { main = first; continue; }
            if (c.TryCast<BoxCollider>() is { } bc) bc.size = Vector3.zero;
            else if (c.TryCast<CapsuleCollider>() is { } cc) { cc.radius = 0; cc.height = 0; }
            else if (c.TryCast<SphereCollider>() is { } sc) sc.radius = 0;
            else c.enabled = false;
        }
        if (!main) return;
        var space = main.transform;
        // The hidden club is turned the way a club lies; turned like our model, the box hugs it instead of standing
        // up through its neighbours.
        if (keep.childCount > 0 && !keep.IsChildOf(space)) space.rotation = keep.GetChild(0).rotation;
        var b = new Bounds();
        var any = false;
        foreach (var f in keep.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = f.sharedMesh;
            if (!mesh || !f.GetComponent<MeshRenderer>() || !f.GetComponent<MeshRenderer>().enabled) continue;
            var mb = mesh.bounds;
            for (var i = 0; i < 8; i++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) != 0 ? 1 : -1, (i & 2) != 0 ? 1 : -1, (i & 4) != 0 ? 1 : -1));
                var p = space.InverseTransformPoint(f.transform.TransformPoint(c));
                if (any) b.Encapsulate(p);
                else { b = new Bounds(p, Vector3.zero); any = true; }
            }
        }
        if (!any) return;
        main.center = b.center;
        main.size = b.size;
    }

    static void Props(InventoryProps props)
    {
        if (!props) return;
        var all = props._propDefinitions.ToArray();
        if (all.Any(d => d._itemId == CtrlId) || !all.Any(d => d._itemId == Binoculars)) return;
        props._propDefinitions.Add(new InventoryProps.PropDefinition { _heldLocator = all.First(d => d._itemId == Binoculars)._heldLocator, _itemId = CtrlId });
    }

    [HarmonyPatch(typeof(Sons.Multiplayer.Client.CoopPlayerRemoteSetup), nameof(Sons.Multiplayer.Client.CoopPlayerRemoteSetup.AddHeldItem))]
    static class RemoteProps
    {
        static void Prefix(Sons.Multiplayer.Client.CoopPlayerRemoteSetup __instance) => Props(__instance._inventoryProps);
    }

    // On the backpack mat: a copy of the club's spot, moved, with our model in place of the club.
    static void Group(int id, Transform template, Vector3 offset, float scale, Quaternion rot)
    {
        if (!template) return;
        var existing = ItemTools.GetInventoryLayoutItemGroup(id);
        if (existing)
        {
            foreach (var r in existing.GetComponentsInChildren<ItemRenderable>(true)) Dress(r.transform, template, Vector3.zero, rot, scale, true);
            return;
        }
        if (ItemTools.GetInventoryLayoutItemGroup(Club) is not { } club) return;
        var group = Clone(club.gameObject, g =>
        {
            g.transform.localPosition += offset;
            var layout = g.GetComponent<InventoryLayoutItemGroup>();
            layout._itemId = id;
            layout._itemData = ItemDatabaseManager.ItemById(id);
            layout._startDisabled = false;
            Hitboxes(g.transform, id, template, scale, rot);
        });
        group.name = id + "LayoutGroup";
        group.SetActive(true);
    }

    static void Hitboxes(Transform root, int id, Transform template, float scale, Quaternion rot)
    {
        foreach (var r in root.GetComponentsInChildren<ItemRenderable>(true))
        {
            r._itemId = id;
            r.name = Hitbox;
            r._createRenderableAsChild = true;
            var box = new GameObject(Container).transform;
            box.SetParent(r.transform, false);
            box.gameObject.layer = r.gameObject.layer;
            Dress(r.transform, template, Vector3.zero, rot, scale, true);
            Pinned.Add(r.__onRenderableLoaded_k__BackingField ??= new UnityEngine.Events.UnityEvent<Transform>());
            Pinned.Add(r.__onRenderableUnloaded_k__BackingField ??= new UnityEngine.Events.UnityEvent());
        }
    }

    // The club inside our copies still streams in: hidden, only its colliders stay.
    [HarmonyPatch(typeof(AssetReferenceRenderable), "OnLoadDone")]
    static class HideClub
    {
        static void Postfix(AssetReferenceRenderable __instance)
        {
            if (__instance.name != Hitbox) return;
            var keep = __instance.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Container);
            foreach (var r in __instance.GetComponentsInChildren<Renderer>(true))
                if (!keep || !r.transform.IsChildOf(keep)) r.forceRenderingOff = true;
            Fit(__instance.transform);
        }
    }

    static GameObject Clone(GameObject source, Action<GameObject> setup)
    {
        var active = source.activeSelf;
        source.SetActive(false);
        var copy = Object.Instantiate(source, source.transform.parent);
        source.SetActive(active);
        setup(copy);
        copy.SetActive(active);
        return copy;
    }

    // The recipes go into the game's crafting system, which hangs under the player (InventorySystem/CraftingSystem, where
    // the SDK looks for it). On one PC it was not there yet when the world started, and the drone and controller were
    // missing from the crafting mat all session: until it is there, it is asked again every 2 seconds.
    static float _recipesAt = -1;
    static int _recipeTries;

    static bool CraftingReady()
    {
#if DEBUG
        // Test only: DRONES_TEST_NOCRAFT=n answers "not there" the first n times.
        if (_testNoCraft-- > 0) return false;
#endif
        return LocalPlayer.Transform && LocalPlayer.Transform.Find("InventorySystem/CraftingSystem")
            && GameState.CraftingSystem && GameState.CraftingSystem._recipeDatabase != null;
    }
#if DEBUG
    static int _testNoCraft = int.TryParse(System.Environment.GetEnvironmentVariable("DRONES_TEST_NOCRAFT"), out var n) ? n : 0;
#endif

    static void TryRecipes()
    {
        if (_recipesAt < 0 || Time.time < _recipesAt) return;
        if (!CraftingReady())
        {
            if (++_recipeTries == 1 || _recipeTries % 30 == 0) Core.Log($"crafting system not there yet (try {_recipeTries}): the drone recipes wait for it");
            _recipesAt = Time.time + 2;
            return;
        }
        _recipesAt = -1;
        Recipes();
        if (_recipeTries > 0) Core.Log($"drone recipes added after {_recipeTries} tries");
    }

    static void Recipes()
    {
        var recipes = GameState.CraftingSystem._recipeDatabase._recipes.ToArray();
        bool Known(int id) => recipes.Any(r => r._resultingItems.Count > 0 && r._resultingItems[0].Id == id);
        if (!Known(DroneId))
            new ItemTools.RecipeBuilder().AddIngredient(CircuitBoard, 1).AddIngredient(Wire, 2).AddIngredient(Tape, 1).AddIngredient(Batteries, 1).AddResult(DroneId).Animation(ItemTools.CraftAnimations.CraftedClub).BuildAndAdd();
        // (The mat makes the first recipe whose parts are all on it. Board, battery and wire alone are part of eight of the
        // game's recipes and of the drone itself, so none of ours may be made of only those. Two sticks: its thumbsticks.)
        if (!Known(CtrlId))
            new ItemTools.RecipeBuilder().AddIngredient(CircuitBoard, 1).AddIngredient(Batteries, 1).AddIngredient(Stick, 2).AddResult(CtrlId).Animation(ItemTools.CraftAnimations.CraftedClub).BuildAndAdd();
        foreach (var (id, template, name) in new[] { (DroneId, DroneTemplate, "Drone"), (CtrlId, CtrlTemplate, "DroneController") })
        {
            if (!template) continue;
            if (ItemTools.GetCraftingResultLayoutItemGroup(id) is { } had)
            {
                foreach (var r in had.GetComponentsInChildren<ItemRenderable>(true)) Dress(r.transform, template, Vector3.zero, Quaternion.Euler(0, 180, 0), id == DroneId ? 0.8f : 1.2f, true);
                continue;
            }
            if (ItemTools.GetCraftingResultLayoutItemGroup(Club) is not { } club) continue;
            var result = Clone(club.gameObject, g =>
            {
                g.GetComponent<CraftingResultLayoutItemGroup>()._itemId = id;
                foreach (var tag in g.GetComponentsInChildren<ItemLocatorTag>(true))
                {
                    tag._itemId = id;
                    tag._name = name;
                }
                Hitboxes(g.transform, id, template, id == DroneId ? 0.8f : 1.2f, Quaternion.Euler(0, 180, 0));
            });
            result.name = name + "LayoutGroup";
            result.SetActive(true);
        }
    }

    static readonly int IdHash = Animator.StringToHash("RightHandHeldItemId"), IdFloatHash = Animator.StringToHash("RightHandHeldItemIdFloat");

    // The arms pick their pose by item id: with the controller they hold it like the binoculars.
    // The game only clears that pose if it still reads the controller's id, so once it is put away we clear ours.
    static bool _posed;

    public static void Tick()
    {
        if (_recipesAt >= 0) TryRecipes();
        var an = LocalPlayer.Animator;
        if (!an) return;
        var id = an.GetInteger(IdHash);
        if (id == CtrlId)
        {
            an.SetInteger(IdHash, Binoculars);
            an.SetFloat(IdFloatHash, Binoculars);
            _posed = true;
        }
        else if (_posed && !Holding)
        {
            _posed = false;
            var held = LocalPlayer.Inventory ? LocalPlayer.Inventory.RightHandItem?._itemID ?? 0 : 0;
            if (id == Binoculars && held != Binoculars)
            {
                an.SetInteger(IdHash, held);
                an.SetFloat(IdFloatHash, held);
            }
        }
    }

    public static void Give()
    {
        var inv = LocalPlayer.Inventory;
        if (!inv) return;
        if (inv.AmountOf(DroneId) < 1) inv.AddItem(DroneId, 1, true, false, null);
        if (inv.AmountOf(CtrlId) < 1) inv.AddItem(CtrlId, 1, true, false, null);
        foreach (var id in new[] { Payload.Grenade, Payload.Molotov, Payload.TimeBomb, Batteries })
            if (inv.AmountOf(id) < 3) inv.AddItem(id, 3, true, false, null);
    }
}

// Pictures shipped inside the dll.
public static class Assets
{
    static readonly Dictionary<string, Texture2D> _tex = new();

    public static Texture2D Tex(string name)
    {
        if (_tex.TryGetValue(name, out var t) && t) return t;
        try
        {
            using var s = typeof(Assets).Assembly.GetManifestResourceStream($"Drones.Assets.{name}.png");
            if (s == null) return null;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Drones" + name, wrapMode = TextureWrapMode.Clamp };
            if (!ImageConversion.LoadImage(t, ms.ToArray(), false)) return null;
            t.hideFlags = HideFlags.HideAndDontSave;
            _tex[name] = t;
            return t;
        }
        catch (Exception e) { Core.Err(e); return null; }
    }
}
