using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EFT;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Builds;
using HarmonyLib;

namespace Liquidwarp.Lootprint.Client;

[HarmonyPatch(typeof(EquipmentBuildsScreen), nameof(EquipmentBuildsScreen.EquipBuild))]
internal static class EquipmentPresets
{
    private static readonly AccessTools.FieldRef<EquipmentBuildsScreen, EquipmentBuild> CurrentBuild =
        AccessTools.FieldRefAccess<EquipmentBuildsScreen, EquipmentBuild>("_currentBuild");
    private static bool _equipping;

    [HarmonyPatch(typeof(EquipmentBuildsScreen), nameof(EquipmentBuildsScreen.UpdatePreview))]
    private static class Preview
    {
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
                var build = CurrentBuild(screen);
                if (build == null || build.BuildType == EEquipmentBuildType.Storage) return;
                var containersSelected = tabs._selectedTab == screen._containersTab;
                screen.SetCurrentBuild(build);
                if (containersSelected) tabs.SelectionChangedHandler(screen._containersTab, true);
            }
            GearClient.Updated += Refresh;
            lifetime.AddDisposable(() =>
            {
                GearClient.Updated -= Refresh;
                Bound.Remove(lifetime);
            });
        }

        private static void Prefix(EquipmentBuildsScreen __instance, EquipmentBuild ____currentBuild,
            BackEndInventoryController ____realInventoryController, ref IEnumerable<Item> notFoundItems,
            TabGroup ____equipmentTabs, UIParent ___UI)
        {
            if (____currentBuild.BuildType == EEquipmentBuildType.Storage || !GearClient.OutOfRaid) return;
            if (Bound.Add(___UI)) Bind(__instance, ____realInventoryController, ____equipmentTabs, ___UI);
            // SetCurrentBuild has already set the Equip icon and disabled the button on simulation errors.
            if (!GearClient.ReadyFor(____realInventoryController) ||
                !__instance._equipButton.Interactable || notFoundItems is ICollection<Item> { Count: 0 }) return;

            var remaining = new List<Item>();
            foreach (var item in notFoundItems)
                if (!GearClient.IsUnlocked(item)) remaining.Add(item);
            notFoundItems = remaining;
            if (remaining.Count == 0) __instance._equipBuildIcon.sprite = __instance._canEquip;
        }
    }

    private static bool Prefix(EquipmentBuildsScreen __instance, EquipmentBuild ____currentBuild,
        BackEndInventoryController ____realInventoryController, bool ____isApplying, UIParent ___UI)
    {
        // The mannequin's storage action transfers from its own equipment, not the stash.
        if (!GearClient.OutOfRaid || ____currentBuild == null || ____currentBuild.BuildType == EEquipmentBuildType.Storage)
            return true;
        if (_equipping || ____isApplying) return false;
        if (!__instance.TryApplyBuild(out var missing, out _)) return false;
        if (missing.Count == 0)
        {
            __instance.ApplyBuild(____currentBuild);
            return false;
        }
        if (GearClient.ReadyFor(____realInventoryController) && !missing.Exists(GearClient.IsUnlocked)) return true;
        GearClient.Run(Equip(__instance, ____currentBuild, ____realInventoryController, ___UI.CancellationToken, missing));
        return false;
    }

    private static async Task Equip(EquipmentBuildsScreen screen, EquipmentBuild build, InventoryController inventory,
        CancellationToken lifetime, List<Item> missing = null, bool allowPartial = false)
    {
        _equipping = true;
        try
        {
            bool Current() => !lifetime.IsCancellationRequested && screen != null && screen.isActiveAndEnabled &&
                ReferenceEquals(build, CurrentBuild(screen)) && GearClient.OutOfRaid;

            var catalogue = GearClient.EnsureCatalogue(inventory);
            bool recheck = missing == null || !catalogue.IsCompleted;
            bool catalogueReady = await catalogue;
            if (!Current() || (recheck && !screen.TryApplyBuild(out missing, out _))) return;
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
                var toBuy = GroupForPurchase(shortages);
                ItemUiContext.Instance.ShowMissingItemsWindow(toBuy, null, false,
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
                PresetItems.NewBodies = assigned;
                try
                {
                    if (!screen.TryApplyBuild(out var remaining, out _)) return;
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
                finally { PresetItems.NewBodies = null; }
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
