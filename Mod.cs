using SonsSdk;
using SonsSdk.Attributes;

namespace Drones;

public class DronesMod : SonsMod, ICustomSaveable<Data>, IOnBeforeLoadSaveReceiver
{
    public string Name => "Drones";
    public bool IncludeInPlayerSave => false;
    public Data Save() => Fleet.Save();
    public void Load(Data data) => Fleet.Load(data);
    public void OnBeforeLoadSave()
    {
        Setup();
        Items.Register();
    }

    bool _setup;

    protected override void OnSdkInitialized() => Setup();

    // (A dedicated server never calls OnSdkInitialized: it sets up here, and there is no player to wait for, the
    // world being up is enough.)
    protected override void OnGameStart()
    {
        Setup();
        Core.Started = true;
    }

    void Setup()
    {
        if (_setup) return;
        _setup = true;
        SonsSaveTools.Register(this);
        Items.Register();
        Core.Boot();
    }

    // Console commands: see Commands.cs (drones_help lists them).
    [DebugCommand("drones_help")] static void CHelp(string a) => Commands.Help(a);
    [DebugCommand("drones_give")] static void CGive(string a) => Commands.Give(a);
    [DebugCommand("drones_status")] static void CStatus(string a) => Commands.Status(a);
    [DebugCommand("drones_recall")] static void CRecall(string a) => Commands.Recall(a);
    [DebugCommand("drones_here")] static void CHere(string a) => Commands.Here(a);
    [DebugCommand("drones_mode")] static void CSetMode(string a) => Commands.SetMode(a);
    [DebugCommand("drones_land")] static void CLand(string a) => Commands.Land(a);
    [DebugCommand("drones_charge")] static void CCharge(string a) => Commands.Charge(a);
    [DebugCommand("drones_fix")] static void CFix(string a) => Commands.Fix(a);
    [DebugCommand("drones_hurt")] static void CHurt(string a) => Commands.Hurt(a);
    [DebugCommand("drones_arm")] static void CArm(string a) => Commands.Arm(a);
    [DebugCommand("drones_pickup")] static void CPickup(string a) => Commands.Pickup(a);
    [DebugCommand("drones_infinite")] static void CEndless(string a) => Commands.Endless(a);
    [DebugCommand("drones_clear")] static void CClear(string a) => Commands.Clear(a);
    [DebugCommand("drones_tune")] static void CTune(string a) => Commands.Tune(a);
}
