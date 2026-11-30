using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;

namespace Liquidwarp.Catalogue.Client;

[BepInPlugin(MyModInfo.MOD_GUID, MyModInfo.MOD_NAME, MyModInfo.MOD_VERSION)]
[BepInDependency("com.SPT.core", MyModInfo.CLIENT_SPT_VERSION)]
[BepInDependency(TraderModding.PluginId, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log;
    private void Awake()
    {
        Log = Logger;
        Settings.Bind(Config);
        var harmony = new Harmony(MyModInfo.MOD_GUID);
        harmony.PatchAll(typeof(Plugin).Assembly);
        if (Chainloader.PluginInfos.TryGetValue(TraderModding.PluginId, out var traderModding) && traderModding.Instance != null)
            TraderModding.Install(traderModding.Instance.GetType().Assembly);
    }
}
