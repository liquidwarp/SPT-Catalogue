using System;
using System.Runtime.CompilerServices;
using EFT.InventoryLogic;
using UnityEngine;

namespace Liquidwarp.Catalogue.Client;

internal static class PreviewTagLayout
{
    private static readonly ConditionalWeakTable<RectTransform, Action> Restores = new();

    internal static void Restore(RectTransform rect)
    {
        if (Restores.TryGetValue(rect, out var restore)) restore();
    }

    internal static void Place(ItemContext binding, RectTransform rect, float width)
    {
        // A refresh can resize the same preview several times before EFT releases the row.
        if (!Restores.TryGetValue(rect, out _)) RememberLayout(binding, rect);
        var height = rect.rect.height;
        rect.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Left, 1f, width);
        rect.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Top, 1f, height);
    }

    private static void RememberLayout(ItemContext binding, RectTransform rect)
    {
        var anchorMin = rect.anchorMin;
        var anchorMax = rect.anchorMax;
        var size = rect.sizeDelta;
        var position = rect.anchoredPosition;
        // The disposal event must not keep its own item context or row alive.
        var owner = new Il2CppSystem.WeakReference(binding);
        Restores.Add(rect, Restore);
        binding.OnDisposed += Restore;

        void Restore()
        {
            if (owner.Target?.TryCast<ItemContext>() is { } context) context.OnDisposed -= Restore;
            Restores.Remove(rect);
            if (rect == null) return;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }
    }
}
