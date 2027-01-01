using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.Reflection;
using CancellationToken = Il2CppSystem.Threading.CancellationToken;
using System.Threading.Tasks;
using EFT;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Builds;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

internal sealed class EquipmentPresets : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(EquipmentBuildsScreen), nameof(EquipmentBuildsScreen.EquipBuild));

    private static bool _equipping;

    private sealed class Preview : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(EquipmentBuildsScreen), nameof(EquipmentBuildsScreen.UpdatePreview));

        private static readonly HashSet<UIParent> Bound = new();

        private static void Bind(EquipmentBuildsScreen screen, BackEndInventoryController inventory, TabGroup tabs, UIParent lifetime)
        {
            // A synchronous reply is already available to this preview. Subscribe after entering
            // so that initial read cannot call SetCurrentBuild from inside UpdatePreview.
            GearClient.Enter(inventory);
            void Refresh()
            {
                if (screen == null || !screen.isActiveAndEnabled || !GearClient.ReadyFor(inventory)) return;
                // EFT keeps input blocked through the final sorting-table move and screen close.
                if (!screen.CanvasGroup.blocksRaycasts) return;
                var build = screen._currentBuild;
                if (build == null || build.BuildType == EEquipmentBuildType.Storage) return;
                var containersSelected = tabs._selectedTab == screen._containersTab;
                screen.SetCurrentBuild(build);
                if (containersSelected) tabs.SelectionChangedHandler(screen._containersTab, true);
            }
            GearClient.Updated += Refresh;
            lifetime.AddDisposable(destroy: () =>
            {
                GearClient.Updated -= Refresh;
                Bound.Remove(lifetime);
            });
        }

        [PatchPrefix]
        private static void Prefix(EquipmentBuildsScreen __instance, ref Il2CppSystem.Collections.Generic.IEnumerable<Item> notFoundItems)
        {
            if (__instance._currentBuild.BuildType == EEquipmentBuildType.Storage || !GearClient.OutOfRaid) return;
            if (Bound.Add(__instance.UI)) Bind(__instance, __instance._realInventoryController, __instance._equipmentTabs, __instance.UI);
            // SetCurrentBuild has already set the Equip icon and disabled the button on simulation errors.
            if (!GearClient.HasEnabledCategories || !GearClient.ReadyFor(__instance._realInventoryController) ||
                !__instance._equipButton.Interactable || notFoundItems.TryCast<Il2CppSystem.Collections.Generic.ICollection<Item>>() is { Count: 0 }) return;

            var remaining = new Il2CppSystem.Collections.Generic.List<Item>();
            foreach (var item in notFoundItems)
                if (!GearClient.IsUnlocked(item)) remaining.Add(item);
            notFoundItems = remaining;
            if (remaining.Count == 0) __instance._equipBuildIcon.sprite = __instance._canEquip;
        }
    }

    [PatchPrefix]
    private static bool Prefix(EquipmentBuildsScreen __instance)
    {
        // The mannequin's storage action transfers from its own equipment, not the stash.
        if (!GearClient.HasEnabledCategories || !GearClient.OutOfRaid ||
            __instance._currentBuild == null || __instance._currentBuild.BuildType == EEquipmentBuildType.Storage)
            return true;
        if (_equipping || __instance._isApplying) return false;
        if (!__instance.TryApplyBuild(out var missing, out _)) return false;
        if (missing.Count == 0)
        {
            __instance.ApplyBuild(__instance._currentBuild);
            return false;
        }
        if (GearClient.ReadyFor(__instance._realInventoryController) && !missing.Exists(GearClient.IsUnlocked)) return true;
        GearClient.Run(Equip(__instance, __instance._currentBuild, __instance._realInventoryController, __instance.UI.CancellationToken, new List<Item>(missing)));
        return false;
    }

    private static async Task Equip(EquipmentBuildsScreen screen, EquipmentBuild build, InventoryController inventory,
        CancellationToken lifetime, List<Item>? missing = null, bool allowPartial = false)
    {
        _equipping = true;
        try
        {
            bool Current() => !lifetime.IsCancellationRequested && screen != null && screen.isActiveAndEnabled &&
                NativeIdentity.Same(build, screen._currentBuild) && GearClient.OutOfRaid;

            var catalogue = GearClient.EnsureCatalogue(inventory);
            bool recheck = !catalogue.IsCompleted;
            bool catalogueReady = await catalogue;
            if (!Current()) return;
            if (missing == null || recheck)
            {
                if (!screen.TryApplyBuild(out var refreshed, out _)) return;
                missing = new List<Item>(refreshed);
            }
            if (missing.Count == 0)
            {
                screen.ApplyBuild(build);
                return;
            }
            if (!catalogueReady)
            {
                GearClient.Warn("Could not load unlocked gear. Try equipping the preset again.");
                return;
            }

            void OfferPurchase(List<Item> shortages, Action equip)
            {
                var toBuy = GroupForPurchase(shortages).ToIl2CppList();
                MissingItemsPrompt.Show(toBuy,
                    () => { if (Current() && !_equipping) equip(); },
                    _ => { if (Current()) screen.FindPresetParts(toBuy); });
            }

            if (!allowPartial)
            {
                var locked = missing.FindAll(item => !GearClient.IsUnlocked(item));
                if (locked.Count > 0)
                {
                    // Shopping or cancelling should leave no partly assembled gear in the stash.
                    OfferPurchase(locked, () => GearClient.Run(Equip(screen, build, inventory, lifetime, allowPartial: true)));
                    return;
                }
            }
            var supplies = allowPartial ? PresetItems.Supplies(build.Equipment, missing) : missing;
            var batch = GearProtocol.PresetSupplies(Shortages(supplies), GearClient.Unlocked);
            if (batch.Count == 0)
            {
                screen.ApplyBuild(build);
                return;
            }
            var roots = await GearClient.Spawn(batch);
            if (roots == null || !Current()) return;
            var assigned = PresetItems.AssignBodies(supplies, roots);

            void Finish(bool partial)
            {
                var previousBodies = PresetItems.NewBodies;
                PresetItems.NewBodies = assigned;
                try
                {
                    if (!screen.TryApplyBuild(out var nativeRemaining, out _)) return;
                    var remaining = new List<Item>(nativeRemaining);
                    var outstanding = partial ? PresetItems.Supplies(build.Equipment, remaining) : remaining;
                    if (outstanding.Exists(GearClient.IsUnlocked))
                    {
                        GearClient.Warn("EFT could not use the issued gear for this preset. Check your stash.");
                        return;
                    }
                    if (remaining.Count > 0 && !partial)
                        OfferPurchase(remaining, () => Finish(true));
                    else
                        screen.ApplyBuild(build);
                }
                finally { PresetItems.NewBodies = previousBodies; }
            }
            Finish(allowPartial);
        }
        finally { _equipping = false; }
    }

    private static IEnumerable<(string, int, bool)> Shortages(List<Item> missing)
    {
        foreach (var item in missing)
            yield return (item.TemplateId, item.StackObjectsCount, item is Weapon);
    }

    private static List<Item> GroupForPurchase(List<Item> missing)
    {
        // EFT's missing-items window accepts the simulation's items, one stack per template.
        var byTemplate = new Dictionary<string, Item>();
        foreach (var item in missing)
        {
            if (byTemplate.TryGetValue(item.TemplateId, out var stack))
                stack.StackObjectsCount += item.StackObjectsCount;
            else
                byTemplate.Add(item.TemplateId, item);
        }
        return new List<Item>(byTemplate.Values);
    }
}
