using System.Collections.Generic;
using System.Reflection;
using CancellationToken = Il2CppSystem.Threading.CancellationToken;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using Il2CppInterop.Runtime;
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
                (!GearSales.CoversTemplate(item.Template) && !(item is CompoundItem { Slots.Length: > 0 }))) return;
            tab = panel.gameObject.AddComponent<ItemUnlockTab>();
        }
        tab.Bind(__instance, __instance.ItemUiContext);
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
    private static readonly HashSet<ItemUnlockTab> Visible = new();
    private GridItemView? _view;
    private ItemUiContext? _context;
    private RectTransform? _tab;
    private bool _placementPending;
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
        if (_placementPending) Canvas.willRenderCanvases -= Place;
        _placementPending = false;
        EndHover();
    }

    internal void Bind(GridItemView view, ItemUiContext context)
    {
        _view = view;
        _context = context;
        if (isActiveAndEnabled) Refresh();
    }

    private void Refresh()
    {
        if (_view == null || _context == null || !_view.IsSearched || !GearClient.NeedsUnlock(_view.Item))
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
        var box = new GameObject("Catalogue unlock badge", Il2CppType.Of<RectTransform>(),
            Il2CppType.Of<Image>(), Il2CppType.Of<HoverTrigger>());
        var image = box.GetComponent<Image>();
        image.color = new Color32(29, 24, 15, 230);
        var tab = image.rectTransform;
        tab.SetParent(transform, false);
        tab.anchorMin = tab.anchorMax = tab.pivot = new Vector2(0, 0.5f);
        tab.sizeDelta = Size;
        tab.anchoredPosition = Vector2.right * Inset;

        var label = new GameObject("Label", Il2CppType.Of<RectTransform>(), Il2CppType.Of<TextMeshProUGUI>()).GetComponent<TextMeshProUGUI>();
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
        Canvas.willRenderCanvases += Place;
    }

    private void Place()
    {
        Canvas.willRenderCanvases -= Place;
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
        Canvas.willRenderCanvases += ShowHint;
    }

    private void ShowHint()
    {
        Canvas.willRenderCanvases -= ShowHint;
        if (_hover == null || _hover.dragging || _context == null || _view == null) return;
        var item = _view.Item;
        var state = (GearClient.IsUnlocked(item), GearClient.LockedAttachments(item));
        if (_tooltip is { CanBeCanceled: true } && state == _shown) return;
        _shown = state;
        _view.HideTooltip();
        _tooltip = _context.Tooltip.Show(Hint(_shown.Unlocked, _shown.Attachments), offset: DefaultOffset, maxWidth: DefaultMaxWidth);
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

    private void EndHover()
    {
        if (_hover == null) return;
        Canvas.willRenderCanvases -= ShowHint;
        _hover = null;
        if (_context != null && _tooltip is { CanBeCanceled: true } && !_tooltip.IsCancellationRequested) _context.Tooltip.Close();
        _tooltip = default;
    }
}
