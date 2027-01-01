using System.Collections.Generic;
using System.Reflection;
using CancellationToken = Il2CppSystem.Threading.CancellationToken;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Liquidwarp.Catalogue.Client;

internal sealed class MenuCataloguePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(MainMenuShowOperation), nameof(MainMenuShowOperation.ActivatePreparedProfile));

    [PatchPrefix]
    private static void Prefix(MainMenuShowOperation __instance)
    {
        var inventory = __instance.InventoryController;
        if (inventory == null) return;
        GearClient.Enter(inventory, bindMenuInventory: true);
        __instance._profileDisposables.AddDisposable(destroy: () => GearClient.LeaveMenu(inventory));
    }
}

internal sealed class ItemUnlockTabPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(GridItemView), nameof(GridItemView.UpdateInfo));

    [PatchPostfix]
    private static void Postfix(GridItemView __instance)
    {
        var panel = __instance._infoPanel;
        if (panel == null || __instance.Caption == null) return;
        if (!panel.TryGetComponent(out ItemUnlockTab tab))
        {
            var item = __instance.Item;
            if (!__instance.IsSearched || item == null || __instance.ItemUiContext == null ||
                (!GearClient.CoversTemplate(item) && !(item is CompoundItem { Slots.Length: > 0 }))) return;
            tab = panel.gameObject.AddComponent<ItemUnlockTab>();
        }
        tab.Bind(__instance);
    }

    private sealed class Mastery : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(SlotItemView), nameof(SlotItemView.ValidateMastering));

        [PatchPostfix]
        private static void Postfix(SlotItemView __instance)
        {
            if (__instance._infoPanel != null && __instance._infoPanel.TryGetComponent(out ItemUnlockTab tab))
                tab.SchedulePlacement();
        }
    }
}

// The panel and its tab share the tile's pool lifetime. Only visible panels receive catalogue updates.
public sealed class ItemUnlockTab(System.IntPtr pointer) : MonoBehaviour(pointer)
{
    private const float Inset = 2f;
    private static readonly Vector2 Size = new(19, 13);
    private static readonly Il2CppSystem.Nullable<Vector2> DefaultOffset = new();
    private static readonly Il2CppSystem.Nullable<float> DefaultMaxWidth = new();
    private static readonly Il2CppReferenceArray<Il2CppSystem.Type> BadgeComponents =
        new([Il2CppType.Of<RectTransform>(), Il2CppType.Of<Image>(), Il2CppType.Of<HoverTrigger>()]);
    private static readonly Il2CppReferenceArray<Il2CppSystem.Type> LabelComponents =
        new([Il2CppType.Of<RectTransform>(), Il2CppType.Of<TextMeshProUGUI>()]);
    private static readonly HashSet<ItemUnlockTab> Visible = new();
    private GridItemView? _view;
    private ItemUiContext? _context;
    private RectTransform? _tab;
    private System.Action? _place;
    private System.Action? _showHint;
    private bool _placementPending;
    private bool _hintPending;
    private PointerEventData? _hover;
    private CancellationToken? _tooltip;
    private (bool Unlocked, int Attachments) _shown;

    static ItemUnlockTab() => GearClient.Updated += RefreshVisible;

    internal static void RefreshVisible()
    {
        foreach (var tab in Visible) tab.Refresh();
    }

    private void OnEnable()
    {
        Visible.Add(this);
        Refresh();
    }

    private void OnDisable()
    {
        Visible.Remove(this);
        if (_placementPending) Canvas.willRenderCanvases -= _place;
        _placementPending = false;
        EndHover();
        _context = null;
    }

    private void OnDestroy()
    {
        // A pooled panel can be hidden and reshown without another UpdateInfo.
        _view = null;
        _tab = null;
    }

    internal void Bind(GridItemView view)
    {
        _view = view;
        if (isActiveAndEnabled) Refresh();
    }

    private void Refresh()
    {
        var context = _view == null ? null : _view.ItemUiContext;
        if (_hover != null && _context != context) EndHover();
        _context = context;
        if (_context == null || !_view!.IsSearched || !GearClient.NeedsUnlock(_view.Item))
        {
            if (_tab != null && _tab.gameObject.activeSelf)
            {
                EndHover();
                _tab.gameObject.SetActive(false);
            }
            return;
        }
        if (_tab == null) _tab = CreateTab(_view);
        _tab.gameObject.SetActive(true);
        SchedulePlacement();
        if (_hover != null && _tooltip is { CanBeCanceled: true } && !_tooltip.IsCancellationRequested) ShowHint();
    }

    private RectTransform CreateTab(GridItemView view)
    {
        var box = new GameObject("Catalogue unlock badge", BadgeComponents);
        var image = box.GetComponent<Image>();
        image.color = new Color32(29, 24, 15, 230);
        var tab = image.rectTransform;
        tab.SetParent(transform, false);
        tab.anchorMin = tab.anchorMax = tab.pivot = new Vector2(0, 0.5f);
        tab.sizeDelta = Size;
        tab.anchoredPosition = Vector2.right * Inset;

        var label = new GameObject("Label", LabelComponents).GetComponent<TextMeshProUGUI>();
        var rect = label.rectTransform;
        rect.SetParent(tab, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        label.font = view.Caption.font;
        label.fontSize = 10;
        label.color = new Color32(255, 210, 110, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        label.text = "+";
        box.GetComponent<HoverTrigger>().Init(Enter, Exit);
        return tab;
    }

    private void OnRectTransformDimensionsChange() => SchedulePlacement();

    internal void SchedulePlacement()
    {
        if (_placementPending || _tab == null || !_tab.gameObject.activeInHierarchy || !(_view is SlotItemView)) return;
        _placementPending = true;
        Canvas.willRenderCanvases += _place ??= Place;
    }

    private void Place()
    {
        if (!_placementPending) return;
        Canvas.willRenderCanvases -= _place;
        _placementPending = false;
        if (_tab == null || _view == null || _view is not SlotItemView slot) return;
        float x = Inset;
        var slider = slot._masteringSlider;
        if (slider != null && slider.gameObject.activeInHierarchy)
        {
            var bar = (RectTransform)slider.transform;
            var panel = (RectTransform)transform;
            var min = panel.InverseTransformPoint(bar.TransformPoint(bar.rect.min));
            var max = panel.InverseTransformPoint(bar.TransformPoint(bar.rect.max));
            x = InsetBesideMastery(panel.rect, Rect.MinMaxRect(min.x, min.y, max.x, max.y));
        }
        _tab.anchoredPosition = Vector2.right * x;
    }

    internal static float InsetBesideMastery(Rect panel, Rect bar)
    {
        var corner = new Vector2(panel.xMin + Inset, panel.center.y - Size.y / 2);
        return new Rect(corner, Size).Overlaps(bar) ? bar.xMax - panel.xMin + Inset : Inset;
    }

    private void Enter(PointerEventData pointer)
    {
        // Unity can enter the child before the parent opens its own tooltip in the same dispatch.
        EndHover();
        _hover = pointer;
        _hintPending = true;
        Canvas.willRenderCanvases += _showHint ??= ShowHint;
    }

    private void ShowHint()
    {
        CancelHint();
        if (_hover == null || _hover.dragging || _context == null || _view == null) return;
        var item = _view.Item;
        var state = (GearClient.IsUnlocked(item), GearClient.LockedAttachments(item));
        if (_tooltip is { CanBeCanceled: true } && state == _shown) return;
        _shown = state;
        _view.HideTooltip();
        var hint = item switch
        {
            Ammo => GearClient.RequiredUnits(item) switch
            {
                1 => "Unlock by owning one unpacked round.",
                var rounds => $"Unlock by owning {rounds} unpacked rounds."
            },
            AmmoBox => "Unpack to count these rounds. Unlocking the ammunition also unlocks its boxes.",
            ThrowWeap => GearClient.RequiredUnits(item) switch
            {
                1 => "Unlock by owning one.",
                var grenades => $"Unlock by owning {grenades} at once."
            },
            Meds or FoodDrink => GearClient.RequiredUnits(item) switch
            {
                1 => "Unlock by owning one unused copy.",
                var copies => $"Unlock by owning {copies} unused copies at once."
            },
            _ => Hint(_shown.Unlocked, _shown.Attachments)
        };
        _tooltip = _context.Tooltip.Show(hint, offset: DefaultOffset, maxWidth: DefaultMaxWidth);
    }

    internal static string Hint(bool unlocked, int attachments)
    {
        var status = unlocked ? "Unlocked" : "Not yet unlocked";
        if (attachments == 0) return status;
        var noun = attachments == 1 ? "attachment" : "attachments";
        return $"{status}\n{attachments} {noun} not yet unlocked";
    }

    private void Exit(PointerEventData pointer)
    {
        EndHover();
        var target = pointer.pointerCurrentRaycast.gameObject;
        if (!pointer.dragging && target != null && _view != null && target.transform.IsChildOf(_view.transform))
            _view.ShowTooltip();
    }

    private void CancelHint()
    {
        if (!_hintPending) return;
        Canvas.willRenderCanvases -= _showHint;
        _hintPending = false;
    }

    private void EndHover()
    {
        if (_hover == null) return;
        CancelHint();
        _hover = null;
        if (_context != null && _tooltip is { CanBeCanceled: true } && !_tooltip.IsCancellationRequested) _context.Tooltip.Close();
        _tooltip = default;
    }
}
