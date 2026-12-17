using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

[BepInPlugin(MyModInfo.MOD_GUID, MyModInfo.MOD_NAME, MyModInfo.MOD_VERSION)]
[BepInDependency("com.sptushonka.core", MyModInfo.CLIENT_SPT_VERSION)]
[BepInDependency("com.sptushonka.custom", MyModInfo.CLIENT_SPT_VERSION)]
public sealed class Plugin : BasePlugin
{
    internal new static ManualLogSource Log = null!; // Set in Load before registering any callbacks.
    public override void Load()
    {
        Log = base.Log;
        Settings.Bind(Config);
        Il2CppInjection.RegisterAll(typeof(Plugin).Assembly, Log);
        new PatchManager(this, autoPatch: true).EnablePatches();
    }
}
