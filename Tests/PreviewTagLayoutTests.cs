using System.Numerics;
using EFT.InventoryLogic;
using Liquidwarp.Catalogue.Client;
using NUnit.Framework;
using UnityEngine;

namespace Liquidwarp.Catalogue.Tests
{
    public sealed class PreviewTagLayoutTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void RepeatedRefreshRestoresOriginalLayoutOnReuseOrDisposal(bool disposeFirst)
        {
            var panel = new RectTransform();
            var original = panel.Layout;
            var context = new ItemContext();
            PreviewTagLayout.Place(context, panel, 60);
            PreviewTagLayout.Place(context, panel, 95);
            Assert.That(panel.sizeDelta.X, Is.EqualTo(95));
            Assert.That(context.ListenerCount, Is.EqualTo(1));

            if (disposeFirst) context.Dispose();
            else PreviewTagLayout.Restore(panel);
            Assert.That(panel.Layout, Is.EqualTo(original));
            Assert.That(context.ListenerCount, Is.Zero);

            // A late disposal from the previous visit must not move the new item's tag.
            panel.anchoredPosition = new Vector2(2, 7);
            var nextLayout = panel.Layout;
            var next = new ItemContext();
            PreviewTagLayout.Place(next, panel, 80);
            context.Dispose();
            Assert.That(panel.sizeDelta.X, Is.EqualTo(80));
            next.Dispose();
            Assert.That(panel.Layout, Is.EqualTo(nextLayout));
        }
    }
}

// Only the members used by the linked layout code. Moving an edge changes all
// four saved properties so the test catches incomplete restoration.
namespace UnityEngine
{
    internal sealed class RectTransform
    {
        internal enum Edge { Left, Top }
        internal Vector2 anchorMin = new(0.2f, 0.3f), anchorMax = new(0.7f, 0.8f);
        internal Vector2 sizeDelta = new(41, 14), anchoredPosition = new(8, 3);
        internal (Vector2, Vector2, Vector2, Vector2) Layout => (anchorMin, anchorMax, sizeDelta, anchoredPosition);
        internal RectTransform rect => this;
        internal float height => sizeDelta.Y;

        internal void SetInsetAndSizeFromParentEdge(Edge edge, float inset, float size)
        {
            int axis = edge == Edge.Left ? 0 : 1;
            anchorMin[axis] = anchorMax[axis] = axis;
            sizeDelta[axis] = size;
            anchoredPosition[axis] = inset;
        }
    }
}

namespace EFT.InventoryLogic
{
    internal sealed class ItemContext
    {
        internal event Action? OnDisposed;
        internal int ListenerCount => OnDisposed?.GetInvocationList().Length ?? 0;
        internal void Dispose() => OnDisposed?.Invoke();
        internal T? TryCast<T>() where T : class => this as T;
    }
}

namespace Il2CppSystem
{
    internal sealed class WeakReference(ItemContext context)
    {
        private readonly System.WeakReference<ItemContext> _owner = new(context);
        internal ItemContext? Target => _owner.TryGetTarget(out var context) ? context : null;
    }
}
