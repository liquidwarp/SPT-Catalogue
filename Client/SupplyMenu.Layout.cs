using System;
using System.Collections.Generic;
using System.Reflection;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.UI;

namespace Liquidwarp.Catalogue.Client;

internal static partial class SupplyMenu
{
    // SetSubInteractions creates the submenu during the call. Its width must be final before
    // EFT decides which side of the hovered category has room for it.
    [ThreadStatic] private static (SimpleContextMenu? Root, bool Submenu, int Count) _showing;

    private sealed class Columns : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(SimpleContextMenu), nameof(SimpleContextMenu.CorrectPosition), [typeof(MarginsRect)]);

        [PatchPrefix]
        private static void Prefix(SimpleContextMenu __instance)
        {
            var (root, submenu, count) = _showing;
            if (count <= SupplyColumns.MaxRows || root == null ||
                __instance != (submenu ? root._interactionButtonsContainer._subMenu : root)) return;

            Bind(__instance, submenu ? root.RectTransform : null);
        }

        private static void Bind(SimpleContextMenu popup, RectTransform? anchor) =>
            BindColumns(popup, () => Arrange(popup, anchor));
    }

    private static readonly Il2CppReferenceArray<Il2CppSystem.Type> LayoutComponents =
        new([Il2CppType.Of<RectTransform>()]);

    private static void Arrange(SimpleContextMenu popup, RectTransform? anchor)
    {
        var buttons = popup._interactionButtonsContainer;
        var container = buttons._buttonsContainer;
        var rows = new List<Transform>(container.childCount);
        // The background and inactive templates share this parent with the live buttons.
        for (int i = 0, length = container.childCount; i < length; i++)
        {
            var child = container.GetChild(i);
            if (child.gameObject.activeSelf && child.TryGetComponent(out SimpleContextMenuButton _))
                rows.Add(child);
        }
        var columns = new SupplyColumns(rows.Count);
        if (columns.Count <= 1) return;

        var rect = popup.RectTransform;
        var originalScale = rect.localScale;
        var layout = new GameObject("Catalogue columns", LayoutComponents);
        buttons._redrawBinder.AddDisposable(destroy: Restore);
        var across = layout.AddComponent<HorizontalLayoutGroup>();
        across.childForceExpandWidth = across.childForceExpandHeight = false;
        across.childControlWidth = across.childControlHeight = true;
        across.spacing = 4;
        layout.transform.SetParent(container, false);

        var spacing = container.TryGetComponent(out VerticalLayoutGroup original) ? original.spacing : 2f;
        int next = 0;
        for (int col = 0; col < columns.Count; col++)
        {
            var column = new GameObject("Column", LayoutComponents).AddComponent<VerticalLayoutGroup>();
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            column.childControlWidth = column.childControlHeight = true;
            column.spacing = spacing;
            var parent = column.transform;
            parent.SetParent(layout.transform, false);
            int end = next + columns.Rows(col);
            while (next < end) rows[next++].SetParent(parent, false);
        }

        // Keep the natural widths of the localized captions whenever they fit.
        LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        float width = Screen.width;
        if (anchor != null)
        {
            var bounds = anchor.rect;
            width = Math.Max(anchor.TransformPoint(bounds.min).x, width - anchor.TransformPoint(bounds.max).x);
        }
        var size = rect.rect;
        var scale = rect.lossyScale;
        float fit = SupplyColumns.ScaleToFit(size.width * scale.x, size.height * scale.y, width, Screen.height);
        if (fit < 1) rect.localScale = originalScale * fit;

        void Restore()
        {
            if (rect != null) rect.localScale = originalScale;
            if (layout == null) return;
            if (container != null) ReturnButtons(container, layout.transform, rows);
            layout.SetActive(false);
            UnityEngine.Object.Destroy(layout);
        }
    }
}
