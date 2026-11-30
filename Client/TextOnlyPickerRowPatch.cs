using EFT.UI.DragAndDrop;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Liquidwarp.Catalogue.Client;

[HarmonyPatch(typeof(TextOnlySelectableSlotItemView), nameof(TextOnlySelectableSlotItemView.NewTextOnlySelectableSlotItemView))]
internal static class TextOnlyPickerRowPatch
{
    private static Image _placeholder;

    private static void Prefix(TextOnlySelectableSlotItemView __instance, out bool __state)
    {
        __state = __instance.MainImage == null;
        if (!__state) return;

        // Item-view hooks can access MainImage during binding, even on a text-only row.
        if (_placeholder == null)
        {
            var child = new GameObject("Catalogue text row image", typeof(RectTransform));
            child.SetActive(false);
            child.transform.SetParent(__instance.transform, false);
            _placeholder = child.AddComponent<Image>();
            _placeholder.raycastTarget = false;
        }
        __instance.MainImage = _placeholder;
    }

    private static void Finalizer(TextOnlySelectableSlotItemView __instance, bool __state)
    {
        if (__state && ReferenceEquals(__instance.MainImage, _placeholder)) __instance.MainImage = null;
    }
}
