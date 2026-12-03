using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;

namespace Liquidwarp.Catalogue.Client;

[BepInPlugin(MyModInfo.MOD_GUID, MyModInfo.MOD_NAME, MyModInfo.MOD_VERSION)]
[BepInDependency("com.sptushonka.custom", MyModInfo.CLIENT_SPT_VERSION)]
public sealed class Plugin : BasePlugin
{
    internal new static ManualLogSource Log;
    public override void Load()
    {
        Log = base.Log;
        Settings.Bind(Config);
        var assembly = typeof(Plugin).Assembly;
        Il2CppInjection.RegisterAll(assembly, Log);
        var harmony = new Harmony(MyModInfo.MOD_GUID);
        harmony.PatchAll(assembly);
    }
}
