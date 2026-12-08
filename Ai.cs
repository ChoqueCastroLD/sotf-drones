using Sons.Ai.Vail.StimuliTypes;
using UnityEngine;

namespace Drones;

// A drone is new to the island's people. Rather than script their answer, the host lets their own AI hear it: the
// buzzing is a noise like any other, so they stop, wonder what that was, come to look and call the others, each as
// its own nature has it. (Flying into one hurts it like any other blow.)
public static class Ai
{
    static GameObject _noise;
    static bool _found;
    public static float Every = 2.5f;
    static float _next;

    static void Find()
    {
        _found = true;
        try
        {
            foreach (var ev in Resources.FindObjectsOfTypeAll<EventStimuli>())
            {
                if (!ev || ev.gameObject.scene.IsValid()) continue;
                if (!_noise && ev.name == "MediumNoiseEventStimuli") _noise = ev.gameObject;
            }
            Core.Log($"ai noise={(bool)_noise}");
        }
        catch (Exception e) { Core.Err(e); }
    }

    public static void Close()
    {
        _found = false;
        _noise = null;
    }

    // Host only, a few times a second at most: one event per flying drone.
    public static void Tick()
    {
        if (!Core.Host || Time.time < _next) return;
        _next = Time.time + Every;
        if (!_found) Find();
        foreach (var d in Fleet.All)
        {
            if (d.Gone || !d.Flying || d.Spinning < 0.5f) continue;
            Emit(_noise, d.Center3);
        }
    }

    static void Emit(GameObject prefab, Vector3 at)
    {
        if (!prefab) return;
        try
        {
            var go = UnityEngine.Object.Instantiate(prefab, at, Quaternion.identity);
            go.name = "DroneStimuli";
            go.SetActive(true);
            var ev = go.GetComponent<EventStimuli>();
            if (ev && !ev._autoFire) ev.Fire();
            UnityEngine.Object.Destroy(go, 4);
        }
        catch (Exception e) { Core.Err(e); }
    }
}
