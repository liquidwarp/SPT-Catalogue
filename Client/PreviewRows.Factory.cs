using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;

namespace Liquidwarp.Catalogue.Client;

internal static partial class PreviewRows
{
    private static readonly Dictionary<string, Item?> ByTemplate = new();
    internal static void Reset() => ByTemplate.Clear();
    internal static bool IsPreview([NotNullWhen(true)] Item? item) =>
        item != null && ByTemplate.TryGetValue(item.StringTemplateId, out var preview) && NativeIdentity.Same(item, preview);

    internal static Item? Get(string id)
    {
        if (ByTemplate.TryGetValue(id, out var item)) return item;
        var factory = Singleton<ItemFactory>.Instance;
        if (factory.ItemTemplates.ContainsKey(id))
        {
            try
            {
                item = GearClient.WeaponBuilds.TryGetValue(id, out var parts)
                    ? BuildWeapon(factory, id, parts)
                    : factory.CreateAndFillItem(id);
                var owner = new ItemController(item, factory.NextId, "Unlocked gear", false, EOwnerType.HideoutProduction);
                item.CurrentAddress = owner.CreateItemAddress();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Could not preview gear {id}: {ex.Message}");
                item = null;
            }
        }
        ByTemplate.Add(id, item);
        return item;
    }

    private static Item BuildWeapon(ItemFactory factory, string template, WeaponBuildPart[] parts)
    {
        if (parts.Length == 0 || parts[0].TemplateId != template || parts[0].ParentIndex != -1)
            throw new InvalidOperationException("Missing standard weapon root.");
        var items = new Item[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            var item = items[i] = factory.CreateItem(factory.NextId, part.TemplateId, null);
            if (i == 0) continue;
            if (part.ParentIndex < 0 || part.ParentIndex >= i || !(items[part.ParentIndex] is CompoundItem parent))
                throw new InvalidOperationException("Invalid standard weapon parent.");
            Slot? slot = null;
            foreach (var candidate in parent.Slots)
                if (candidate.ID == part.SlotId) { slot = candidate; break; }
            if (slot == null || slot.ContainedItem != null || !slot.CanAccept(item))
                throw new InvalidOperationException($"Cannot mount {part.TemplateId} in {part.SlotId}.");
            slot.Add(item);
        }
        return items[0];
    }
}
