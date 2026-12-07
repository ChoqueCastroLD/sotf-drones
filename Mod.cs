using SonsSdk;
using SonsSdk.Attributes;

namespace Drones;

public class DronesMod : SonsMod, ICustomSaveable<Data>, IOnBeforeLoadSaveReceiver
{
    public string Name => "Drones";
    public bool IncludeInPlayerSave => false;
    public Data Save() => Fleet.Save();
    public void Load(Data data) => Fleet.Load(data);
    public void OnBeforeLoadSave() => Items.Register();

    protected override void OnSdkInitialized()
    {
        SonsSaveTools.Register(this);
        Items.Register();
        Core.Boot();
    }

    // drones_give: a drone and a controller. drones_status: every drone. drones_tune <name> <value>: a tunable.
    [DebugCommand("drones_give")] static void Give(string _) => Items.Give();
    [DebugCommand("drones_status")] static void Status(string _) => Core.Log(Fleet.Status());
    [DebugCommand("drones_tune")] static void Tune(string args) => Tunables.Set(args);
}
