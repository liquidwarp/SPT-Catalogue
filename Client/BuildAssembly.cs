using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Screens;
using HarmonyLib;

namespace Liquidwarp.Catalogue.Client;

[HarmonyPatch(typeof(EditBuildScreen), nameof(EditBuildScreen.TryToAssembleBuild))]
internal static class BuildAssembly
{
    internal static readonly AccessTools.FieldRef<EditBuildScreen, Item> Target =
        AccessTools.FieldRefAccess<EditBuildScreen, Item>("_itemBody");
    internal static readonly AccessTools.FieldRef<EditBuildScreen, Item> Plan =
        AccessTools.FieldRefAccess<EditBuildScreen, Item>("Item");
    private static readonly AccessTools.FieldRef<EditBuildScreen, List<Item>> PlayerItems =
        AccessTools.FieldRefAccess<EditBuildScreen, List<Item>>("_playerItems");
    private static bool _assembling;
    // EFT immediately asks for shortages again when the click continues into its native buy/assemble flow.
    [ThreadStatic] private static (EditBuildScreen Screen, Weapon Body, Weapon Plan, List<SpawnLine> Missing) _nativeClick;

    internal static bool CanSupplyBody(EditBuildScreen screen, Weapon plan) =>
        Target(screen) == null && GearClient.ReadyFor(screen.InventoryController) && GearClient.IsUnlocked(plan);

    [HarmonyPatch(typeof(EditBuildScreen), nameof(EditBuildScreen.CheckForVitalParts))]
    private static class Availability
    {
        private static void Postfix(EditBuildScreen __instance, bool ___RefreshingWeapon)
        {
            if (!___RefreshingWeapon && Plan(__instance) is Weapon plan && CanSupplyBody(__instance, plan))
                __instance.SetItemReadyToAssembleActive(true);
        }
    }

    [HarmonyPatch(typeof(EditBuildScreen), nameof(EditBuildScreen.OpenSelectBodyWindow))]
    private static class BodyPicker
    {
        private static bool Prefix(EditBuildScreen __instance, bool force, Item[] ____acceptableWeaponBodies, UIParent ___UI)
        {
            if (force || Target(__instance) != null || Plan(__instance) is not Weapon plan ||
                !GearClient.OutOfRaid || ____acceptableWeaponBodies is not { Length: > 0 }) return true;
            var read = GearClient.CurrentRead;
            if (read.IsCompleted) return !CanSupplyBody(__instance, plan);
            GearClient.Run(OpenIfLocked(__instance, plan, read, ___UI.CancellationToken));
            return false;
        }

        private static async Task OpenIfLocked(EditBuildScreen screen, Weapon plan, Task read, CancellationToken lifetime)
        {
            await read;
            if (!lifetime.IsCancellationRequested && screen != null && screen.isActiveAndEnabled && GearClient.OutOfRaid &&
                ReferenceEquals(Plan(screen), plan) && Target(screen) == null && !CanSupplyBody(screen, plan))
                screen.OpenSelectBodyWindow(false);
        }
    }

    internal static List<SpawnLine> Missing(EditBuildScreen screen, Weapon target)
    {
        if (Plan(screen) is not Weapon plan) return new();
        var required = new BuildSupplies(screen, target).Missing(plan).ConvertAll(part => part.StringTemplateId);
        return GearProtocol.Missing(required, Array.Empty<string>());
    }

    private static bool Prefix(EditBuildScreen __instance, UIParent ___UI)
    {
        _nativeClick = default;
        if (!GearClient.OutOfRaid || Plan(__instance) is not Weapon plan) return true;
        var target = Target(__instance) as Weapon;
        if (target == null && !CanSupplyBody(__instance, plan)) return true;
        if (_assembling) return false;
        if (target == null)
        {
            GearClient.Run(Assemble(__instance, null, plan, null, ___UI.CancellationToken));
            return false;
        }
        var missing = Missing(__instance, target);
        if (missing.Count == 0 || (GearClient.ReadyFor(__instance.InventoryController) && GearClient.CurrentRead.IsCompleted &&
            !missing.Exists(line => GearClient.Unlocked.Contains(line.TemplateId))))
        {
            _nativeClick = (__instance, target, plan, missing);
            return true;
        }
        GearClient.Run(Assemble(__instance, target, plan, missing, ___UI.CancellationToken));
        return false;
    }

    private static void Finalizer() => _nativeClick = default;

    internal static List<SpawnLine> MissingForPreview(EditBuildScreen screen, Weapon target)
    {
        if (!ReferenceEquals(_nativeClick.Screen, screen) || !ReferenceEquals(_nativeClick.Body, target) ||
            !ReferenceEquals(_nativeClick.Plan, Plan(screen)))
            return Missing(screen, target);
        var missing = _nativeClick.Missing;
        _nativeClick = default;
        return missing;
    }

    private static async Task Assemble(EditBuildScreen screen, Weapon target, Weapon plan, List<SpawnLine> missing,
        CancellationToken lifetime, bool allowPartial = false)
    {
        _assembling = true;
        try
        {
            var planHash = plan.GetHashSum();
            bool Current() => !lifetime.IsCancellationRequested && screen != null && screen.isActiveAndEnabled &&
                GearClient.OutOfRaid && ReferenceEquals(Target(screen), target) && ReferenceEquals(Plan(screen), plan) &&
                plan.GetHashSum() == planHash;

            var inventory = screen.InventoryController;
            var catalogue = GearClient.EnsureCatalogue(inventory);
            bool recheck = !catalogue.IsCompleted;
            var ready = await catalogue;
            if (!Current()) return;
            if (recheck && target != null) missing = Missing(screen, target);
            if (!ready && (target == null || missing.Count > 0))
            {
                GearClient.Warn("Could not load unlocked gear. Try assembling the preset again.");
                return;
            }
            if (target == null)
            {
                if (!CanSupplyBody(screen, plan)) return;
                var build = StandaloneBuild.Prepare(plan, out var locked);
                if (locked.Count > 0 && !allowPartial)
                {
                    ItemUiContext.Instance.ShowMissingItemsWindow(locked, null, false,
                        () => { if (Current() && !_assembling) GearClient.Run(Assemble(screen, null, plan, null, lifetime, true)); },
                        _ => { if (Current()) StandaloneBuild.FindParts(screen, plan, locked); });
                    return;
                }
                if (locked.Count > 0 && build.BuildParts.Length == 1)
                {
                    GearClient.Warn("Unlock the missing attachments before assembling this build.");
                    return;
                }
                var issued = await GearClient.Spawn(new[] { build });
                if (issued != null)
                    EFT.Communications.NotificationManager.DisplayMessageNotification("Weapon build added to your stash.");
                return;
            }
            missing.RemoveAll(line => !GearClient.Unlocked.Contains(line.TemplateId));
            if (missing.Count > 0)
            {
                if (await GearClient.Spawn(missing) == null || !Current()) return;
                PlayerItems(screen) = new List<Item>(inventory.Inventory.GetPlayerItems(EPlayerItems.Stash));
                screen.method_15();
            }
            var installed = WeaponAssembler.GetInstalledMods(target);
            List<Item> remaining;
            if (missing.Count == 0) _nativeClick = (screen, target, plan, missing);
            try { remaining = screen.GetMissingBuildItems(installed); }
            finally { _nativeClick = default; }
            foreach (var item in remaining)
                if (GearClient.IsUnlocked(item))
                {
                    GearClient.Warn("EFT could not use the issued parts for this preset. Check your stash.");
                    return;
                }
            if (remaining.Count == 0)
                await screen.PerformAssemble(installed);
            else
                ItemUiContext.Instance.ShowMissingItemsWindow(remaining, null, false,
                    () => { if (Current()) GearClient.Run(screen.PerformAssemble(installed)); },
                    _ => { if (Current()) screen.FindBuildParts(true, installed); });
        }
        finally { _assembling = false; }
    }
}

[HarmonyPatch(typeof(WeaponAssembler), nameof(WeaponAssembler.Assemble))]
internal static class DiscardUnfittedParts
{
    private static void Prefix(Weapon itemBody, InventoryController inventoryController, out List<Mod> __state)
    {
        __state = null;
        if (!Settings.DiscardParts.Value || !GearClient.OutOfRaid ||
            EftScreenManager.Instance.CurrentScreenController is not EditBuildScreen.EditBuildScreenController editor ||
            editor.Closed || editor.Item != itemBody || editor.InventoryController != inventoryController) return;

        __state = BuildSupplies.Parts(itemBody);
        // EFT can empty a cylinder while stowing it. Remember that it was loaded.
        __state.RemoveAll(part => part is Magazine { Count: > 0 });
    }

    private static void Postfix(InventoryController inventoryController, List<Mod> __state, ref Task<bool> __result)
    {
        if (__state is { Count: > 0 }) __result = DiscardAfter(__result, inventoryController, __state);
    }

    private static async Task<bool> DiscardAfter(Task<bool> assembly, InventoryController inventory, List<Mod> fitted)
    {
        if (!await assembly) return false;
        try
        {
            var stash = inventory.Inventory.Stash.Grid;
            foreach (var part in fitted)
            {
                if (part.CurrentAddress?.Container != stash || !OnlyFittedParts(part, fitted) ||
                    ItemManipulator.HasLockedContent(part, out _)) continue;
                await ReplaceModdingPartPatch.SubmitDiscard(inventory, ItemManipulator.Discard(part, inventory, simulate: true));
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogError(ex);
            GearClient.Warn("The weapon was assembled, but cleanup could not finish. Check your stash.");
        }
        return true;
    }

    private static bool OnlyFittedParts(Mod part, List<Mod> fitted)
    {
        // Discard removes the entire tree. Protect anything added or loaded since the snapshot.
        foreach (var item in part.GetAllItems())
            if (item is not Mod mod || !fitted.Contains(mod) || mod is Magazine { Count: > 0 }) return false;
        return true;
    }
}

[HarmonyPatch(typeof(EditBuildScreen), nameof(EditBuildScreen.GetMissingBuildItems))]
internal static class MissingBuildItemsPatch
{
    private static void Postfix(EditBuildScreen __instance, Item ____itemBody, ref List<Item> __result)
    {
        if (!GearClient.Ready || __result == null || !(____itemBody is Weapon target)) return;
        // EFT can count the same physical attachment as installed and available. Correct earned shortages
        // by quantity and preserve the native result (and any other provider's entries) for locked parts.
        var counts = new Dictionary<string, int>();
        foreach (var line in BuildAssembly.MissingForPreview(__instance, target))
            if (GearClient.Unlocked.Contains(line.TemplateId)) counts[line.TemplateId] = line.Quantity;
        if (counts.Count == 0 && !__result.Exists(GearClient.IsUnlocked)) return;
        var missing = new List<Item>(__result.Count);
        bool changed = false;
        foreach (var item in __result)
        {
            if (GearClient.IsUnlocked(item))
            {
                if (!counts.TryGetValue(item.TemplateId, out var count) || count == 0) { changed = true; continue; }
                counts[item.TemplateId] = count - 1;
            }
            missing.Add(item);
        }
        foreach (var item in __instance.GetItemsInBuild())
        {
            if (counts.TryGetValue(item.TemplateId, out var count) && count > 0)
            {
                missing.Add(item);
                counts[item.TemplateId] = count - 1;
                changed = true;
            }
        }
        if (changed) __result = missing;
    }
}
