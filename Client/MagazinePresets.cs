using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Diz.LanguageExtensions;
using EFT;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using Native = Il2CppSystem.Collections.Generic;
using NativeTask = Il2CppSystem.Threading.Tasks.Task<Diz.LanguageExtensions.Option>;

namespace Liquidwarp.Catalogue.Client;

internal sealed class MagazinePresets : ModulePatch
{
    // The window inlines FindMissingItems. Only its shopping list should omit spawnable rounds.
    // Both the supply calculation and EFT's actual load run on an independent selection.
    private sealed class Shopping : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(MagPreset), nameof(MagPreset.FindAmmo));

        [PatchPostfix]
        private static void Postfix(Native.IEnumerable<Magazine> magazines, Native.Dictionary<MongoID, int> missingItems)
        {
            if (!GearClient.Categories.Ammunition || !GearClient.Ready || missingItems == null || missingItems.Count == 0) return;
            var context = ItemUiContext.Instance;
            if (context == null) return;
            var window = context._magPresetWindow;
            // EFT can reuse the editor's selection for the real load when no grant is needed.
            if (window == null || !window.isActiveAndEnabled || window._loadingInProgress || !GearClient.ReadyFor(window._controller) ||
                !NativeIdentity.Same(window._selectedMags, magazines)) return;
            var remove = new List<MongoID>();
            foreach (var key in missingItems.Keys)
                if (GearClient.Unlocked.Contains(key)) remove.Add(key);
            foreach (var key in remove) missingItems.Remove(key);
        }
    }

    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(ItemUiContext), nameof(ItemUiContext.ApplyMagPreset));

    [System.ThreadStatic] private static bool _resuming;

    [PatchPrefix]
    private static bool Prefix(ItemUiContext __instance, MagPreset preset, Native.IReadOnlyCollection<Magazine> magazines,
        ref NativeTask __result)
    {
        if (_resuming || !GearClient.Categories.Ammunition || !GearClient.ReadyFor(__instance._inventoryController)) return true;
        var selected = new Native.List<Magazine>();
        foreach (var magazine in magazines)
        {
            if (!Supplies.Owned(magazine)) return true;
            selected.Add(magazine);
        }
        if (selected.Count == 0) return true;
        var missing = preset.FindMissingItems(selected, __instance._inventoryController.Inventory);
        var shortages = new List<(string, int, bool)>();
        foreach (var pair in missing)
            shortages.Add((pair.Key, pair.Value, false));
        // EFT rejects the entire load if even one required round is still missing.
        var batch = GearProtocol.PresetSupplies(shortages, GearClient.Unlocked, requireAll: true);
        if (batch.Count == 0) return true;
        __result = Supply(__instance, preset, selected, batch).ToIl2Cpp();
        return false;
    }

    private static async Task<Option> Supply(ItemUiContext context, MagPreset preset, Native.List<Magazine> selected,
        List<SpawnLine> batch)
    {
        var inventory = GearClient.Inventory;
        if (await GearClient.Spawn(batch) == null || context == null || !GearClient.ReadyFor(inventory) ||
            !NativeIdentity.Same(context._inventoryController, inventory)) return new Option(Error.Skip);
        foreach (var magazine in selected)
            if (!Supplies.Owned(magazine)) return new Option(Error.Skip);
        NativeTask load;
        _resuming = true;
        try { load = context.ApplyMagPreset(preset, selected); }
        finally { _resuming = false; }
        return await load.AsManaged();
    }
}
