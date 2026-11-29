using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;

namespace Liquidwarp.Lootprint.Client;

[HarmonyPatch(typeof(EditBuildScreen), nameof(EditBuildScreen.TryToAssembleBuild))]
internal static class BuildAssembly
{
    private static readonly AccessTools.FieldRef<EditBuildScreen, Item> Target =
        AccessTools.FieldRefAccess<EditBuildScreen, Item>("_itemBody");
    private static readonly AccessTools.FieldRef<EditBuildScreen, Item> Plan =
        AccessTools.FieldRefAccess<EditBuildScreen, Item>("Item");
    private static readonly AccessTools.FieldRef<EditBuildScreen, List<Item>> PlayerItems =
        AccessTools.FieldRefAccess<EditBuildScreen, List<Item>>("_playerItems");
    private static bool _assembling;
    // EFT immediately asks for shortages again when the click continues into its native buy/assemble flow.
    [ThreadStatic] private static (EditBuildScreen Screen, Weapon Body, Weapon Plan, List<SpawnLine> Missing) _nativeClick;

    internal static List<SpawnLine> Missing(EditBuildScreen screen, Weapon target)
    {
        if (Plan(screen) is not Weapon plan) return new();
        var required = PartsInAssemblyOrder(plan);
        foreach (var installed in PartsInAssemblyOrder(target)) required.Remove(installed);
        if (required.Count == 0) return new();

        var looseByTemplate = new Dictionary<string, Queue<Mod>>();
        foreach (var template in required)
            if (!looseByTemplate.ContainsKey(template)) looseByTemplate.Add(template, new Queue<Mod>());
        foreach (var item in screen.InventoryController.Inventory.GetPlayerItems(EPlayerItems.Stash))
            if (item is Mod mod && mod.Parent.Container.ParentItem.IsContainer &&
                looseByTemplate.TryGetValue(mod.StringTemplateId, out var copies) && screen.IsAcceptableItem(mod))
                copies.Enqueue(mod);

        // EFT takes the first loose copy in stash order. Only that copy can supply its fitted children.
        var selectedRoots = new List<string>();
        for (var i = 0; i < required.Count; i++)
        {
            var copies = looseByTemplate[required[i]];
            if (copies.Count == 0) continue;
            selectedRoots.Add(required[i]);
            UseFittedParts(copies.Dequeue(), required, i + 1);
        }
        return GearProtocol.Missing(required, selectedRoots);
    }

    private static List<string> PartsInAssemblyOrder(Weapon weapon)
    {
        var slots = new Stack<Slot>(weapon.Slots);
        foreach (var chamber in weapon.Chambers) slots.Push(chamber);
        return WeaponAssembler.ConvertSlotsLayerByLayer(slots, (mod, _) => mod.StringTemplateId);
    }

    private static void UseFittedParts(Mod parent, List<string> required, int startIndex)
    {
        foreach (var slot in parent.Slots)
        {
            if (slot.ContainedItem is not Mod child) continue;
            var index = required.IndexOf(child.StringTemplateId, startIndex);
            if (index < 0) continue;
            required.RemoveAt(index);
            UseFittedParts(child, required, startIndex);
        }
    }

    private static bool Prefix(EditBuildScreen __instance, UIParent ___UI)
    {
        _nativeClick = default;
        if (!GearClient.OutOfRaid || Target(__instance) is not Weapon target || Plan(__instance) is not Weapon plan) return true;
        if (_assembling) return false;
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
        CancellationToken lifetime)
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
            if (recheck) missing = Missing(screen, target);
            if (missing.Count > 0 && !ready)
            {
                GearClient.Warn("Could not load unlocked gear. Try assembling the preset again.");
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
