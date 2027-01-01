using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.Reflection;
using CancellationToken = Il2CppSystem.Threading.CancellationToken;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Screens;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

internal sealed class BuildAssembly : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(EditBuildScreen), nameof(EditBuildScreen.TryToAssembleBuild));

    private const string CatalogueUnavailable = "Could not load unlocked gear. Try assembling the preset again.";
    private static bool _assembling;
    // EFT immediately asks for shortages again when the click continues into its native buy/assemble flow.
    private readonly record struct AssemblyClick(EditBuildScreen Screen, Weapon Body, Weapon Plan, List<SpawnLine> Missing);
    [ThreadStatic] private static AssemblyClick _nativeClick;

    private sealed class Availability : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(EditBuildScreen), nameof(EditBuildScreen.CheckForVitalParts));

        [PatchPostfix]
        private static void Postfix(EditBuildScreen __instance)
        {
            if (!__instance.RefreshingWeapon && __instance.Item is Weapon plan && StandaloneBuild.CanSupplyBody(__instance, plan))
                __instance.SetItemReadyToAssembleActive(true);
        }
    }

    private sealed class BodyPicker : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(EditBuildScreen), nameof(EditBuildScreen.OpenSelectBodyWindow),
                [typeof(bool)]);

        [PatchPrefix]
        private static bool Prefix(EditBuildScreen __instance, bool force)
        {
            if (force || __instance._itemBody != null || __instance.Item is not Weapon plan ||
                !GearClient.OutOfRaid || __instance._acceptableWeaponBodies is not { Length: > 0 }) return true;
            var read = GearClient.CurrentRead;
            if (read.IsCompleted) return !StandaloneBuild.CanSupplyBody(__instance, plan);
            GearClient.Run(OpenIfLocked(__instance, plan, read, __instance.UI.CancellationToken));
            return false;
        }

        private static async Task OpenIfLocked(EditBuildScreen screen, Weapon plan, Task read, CancellationToken lifetime)
        {
            await read;
            if (!lifetime.IsCancellationRequested && screen != null && screen.isActiveAndEnabled && GearClient.OutOfRaid &&
                NativeIdentity.Same(screen.Item, plan) && screen._itemBody == null && !StandaloneBuild.CanSupplyBody(screen, plan))
                screen.OpenSelectBodyWindow(false);
        }
    }

    internal static List<SpawnLine> Missing(EditBuildScreen screen, Weapon target)
    {
        if (screen.Item is not Weapon plan) return new();
        var missing = new BuildSupplies(screen, target).Missing(plan);
        return GearProtocol.GroupMissingParts(missing.ConvertAll(part => part.StringTemplateId));
    }

    [PatchPrefix]
    private static bool Prefix(EditBuildScreen __instance, out AssemblyClick __state)
    {
        __state = _nativeClick;
        _nativeClick = default;
        if (!GearClient.Categories.Gear || !GearClient.OutOfRaid || __instance.Item is not Weapon plan) return true;
        var target = __instance._itemBody as Weapon;
        if (target == null && !StandaloneBuild.CanSupplyBody(__instance, plan)) return true;
        if (_assembling) return false;
        if (target == null)
        {
            GearClient.Run(AssembleStandalone(__instance, plan, __instance.UI.CancellationToken));
            return false;
        }
        var missing = Missing(__instance, target);
        if (missing.Count == 0 || (GearClient.ReadyFor(__instance.InventoryController) && GearClient.CurrentRead.IsCompleted &&
            !missing.Exists(line => GearClient.Unlocked.Contains(line.TemplateId))))
        {
            _nativeClick = new(__instance, target, plan, missing);
            return true;
        }
        GearClient.Run(AssembleOwned(__instance, target, plan, missing, __instance.UI.CancellationToken));
        return false;
    }

    [PatchFinalizer]
    private static void Finalizer(AssemblyClick __state) => _nativeClick = __state;

    internal static List<SpawnLine> MissingForPreview(EditBuildScreen screen, Weapon target)
    {
        if (!NativeIdentity.Same(_nativeClick.Screen, screen) || !NativeIdentity.Same(_nativeClick.Body, target) ||
            !NativeIdentity.Same(_nativeClick.Plan, screen.Item))
            return Missing(screen, target);
        var missing = _nativeClick.Missing;
        _nativeClick = default;
        return missing;
    }

    private static bool StillEditing(EditBuildScreen screen, Weapon? target, Weapon plan, int planHash, CancellationToken lifetime) =>
        !lifetime.IsCancellationRequested && screen != null && screen.isActiveAndEnabled && GearClient.OutOfRaid &&
        NativeIdentity.Same(screen._itemBody, target) && NativeIdentity.Same(screen.Item, plan) && plan.GetHashSum() == planHash;

    private static void FindParts(EditBuildScreen screen, Weapon plan, List<Item> locked)
    {
        if (EftScreenManager.Instance.CurrentScreenController.TryCast<EditBuildScreen.EditBuildScreenController>() is not { } editor ||
            editor.Closed || editor.Screen != screen) return;
        var counts = new Il2CppSystem.Collections.Generic.Dictionary<string, int>();
        foreach (var part in locked)
        {
            counts.TryGetValue(part.StringTemplateId, out var count);
            counts[part.StringTemplateId] = count + 1;
        }
        var session = editor.Session;
        session.EquipmentBuildsStorage.SearchBuildOnRagfair(new BuildItemSearchValue
        {
            BuildName = session.WeaponBuildsStorage.FindBuild(plan)?.HandbookName, BuildItems = counts, BuildCount = 1
        });
    }

    private static async Task AssembleStandalone(EditBuildScreen screen, Weapon plan, CancellationToken lifetime,
        bool allowPartial = false)
    {
        _assembling = true;
        try
        {
            var planHash = plan.GetHashSum();
            bool Current() => StillEditing(screen, null, plan, planHash, lifetime);

            var ready = await GearClient.EnsureCatalogue(screen.InventoryController);
            if (!Current()) return;
            if (!ready)
            {
                GearClient.Warn(CatalogueUnavailable);
                return;
            }
            if (!StandaloneBuild.CanSupplyBody(screen, plan)) return;
            var build = StandaloneBuild.Prepare(plan, out var locked);
            if (locked.Count > 0 && !allowPartial)
            {
                MissingItemsPrompt.Show(locked.ToIl2CppList(),
                    () =>
                    {
                        if (Current() && !_assembling)
                            GearClient.Run(AssembleStandalone(screen, plan, lifetime, allowPartial: true));
                    },
                    _ => { if (Current()) FindParts(screen, plan, locked); });
                return;
            }
            if (locked.Count > 0 && build.BuildParts is { Length: 1 })
            {
                GearClient.Warn("Unlock the missing attachments before assembling this build.");
                return;
            }
            if (await GearClient.Spawn(new[] { build }) != null)
                EFT.Communications.NotificationManager.DisplayMessageNotification("Weapon build added to your stash.");
        }
        finally { _assembling = false; }
    }

    private static async Task AssembleOwned(EditBuildScreen screen, Weapon target, Weapon plan, List<SpawnLine> missing,
        CancellationToken lifetime)
    {
        _assembling = true;
        try
        {
            var planHash = plan.GetHashSum();
            bool Current() => StillEditing(screen, target, plan, planHash, lifetime);

            var inventory = screen.InventoryController;
            var catalogue = GearClient.EnsureCatalogue(inventory);
            bool recheck = !catalogue.IsCompleted;
            var ready = await catalogue;
            if (!Current()) return;
            if (recheck) missing = Missing(screen, target);
            if (!ready && missing.Count > 0)
            {
                GearClient.Warn(CatalogueUnavailable);
                return;
            }
            missing.RemoveAll(line => !GearClient.Unlocked.Contains(line.TemplateId));
            if (missing.Count > 0)
            {
                if (await GearClient.Spawn(missing) == null || !Current()) return;
                screen._playerItems = inventory.Inventory.GetPlayerItems(EPlayerItems.Stash).ToIl2CppList();
                screen.UpdateManipulationItems();
            }
            var installed = WeaponAssembler.GetInstalledMods(target);
            Il2CppSystem.Collections.Generic.List<Item> remaining;
            var previousClick = _nativeClick;
            _nativeClick = missing.Count == 0 ? new(screen, target, plan, missing) : default;
            try { remaining = screen.GetMissingBuildItems(installed); }
            finally { _nativeClick = previousClick; }
            foreach (var item in remaining)
                if (GearClient.IsUnlocked(item))
                {
                    GearClient.Warn("EFT could not use the issued parts for this preset. Check your stash.");
                    return;
                }
            if (remaining.Count == 0)
                await screen.PerformAssemble().AsManaged();
            else
                MissingItemsPrompt.Show(remaining,
                    () => { if (Current()) GearClient.Run(screen.PerformAssemble().AsManaged()); },
                    _ => { if (Current()) screen.FindBuildParts(true, installed); });
        }
        finally { _assembling = false; }
    }
}

internal sealed class DiscardUnfittedParts : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(WeaponAssembler), nameof(WeaponAssembler.Assemble));

    [PatchPrefix]
    private static void Prefix(Weapon itemBody, InventoryController inventoryController, out List<Mod>? __state)
    {
        __state = null;
        if (!Settings.DiscardParts.Value || !GearClient.Ready || !GearClient.Categories.Gear ||
            EftScreenManager.Instance.CurrentScreenController.TryCast<EditBuildScreen.EditBuildScreenController>() is not { } editor ||
            editor.Closed || !NativeIdentity.Same(editor.Item, itemBody) || !NativeIdentity.Same(editor.InventoryController, inventoryController)) return;

        __state = BuildSupplies.Parts(itemBody);
        // EFT can empty a cylinder while stowing it. Remember that it was loaded.
        __state.RemoveAll(part => part is Magazine { Count: > 0 });
    }

    [PatchPostfix]
    private static void Postfix(InventoryController inventoryController, List<Mod>? __state, ref Il2CppSystem.Threading.Tasks.Task<bool> __result)
    {
        if (__state is { Count: > 0 })
            __result = DiscardAfter(__result, inventoryController, __state).ToIl2Cpp();
    }

    private static async Task<bool> DiscardAfter(Il2CppSystem.Threading.Tasks.Task<bool> assembly, InventoryController inventory, List<Mod> fitted)
    {
        if (!await assembly.AsManaged()) return false;
        if (!GearClient.Ready || !GearClient.Categories.Gear) return true;
        try
        {
            var stash = inventory.Inventory.Stash.Grid;
            foreach (var part in fitted)
            {
                if (!NativeIdentity.Same(part.CurrentAddress?.Container, stash) || !OnlyFittedParts(part, fitted) ||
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

internal sealed class MissingBuildItemsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(EditBuildScreen), nameof(EditBuildScreen.GetMissingBuildItems));

    [PatchPostfix]
    private static void Postfix(EditBuildScreen __instance, ref Il2CppSystem.Collections.Generic.List<Item> __result)
    {
        if (!GearClient.Categories.Gear || !GearClient.Ready || __result == null || !(__instance._itemBody is Weapon target)) return;
        // EFT can count the same physical attachment as installed and available. Correct earned shortages
        // by quantity and preserve the native result (and any other provider's entries) for locked parts.
        var counts = new Dictionary<string, int>();
        foreach (var line in BuildAssembly.MissingForPreview(__instance, target))
            if (GearClient.Unlocked.Contains(line.TemplateId)) counts[line.TemplateId] = line.Quantity;
        if (counts.Count == 0 && !__result.Exists(GearClient.IsUnlocked)) return;
        var missing = new Il2CppSystem.Collections.Generic.List<Item>(__result.Count);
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
