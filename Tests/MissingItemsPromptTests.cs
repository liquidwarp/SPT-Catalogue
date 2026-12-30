using System.Runtime.CompilerServices;
using EFT.UI;
using Liquidwarp.Catalogue.Client;
using NUnit.Framework;

namespace Liquidwarp.Catalogue.Tests
{
    [NonParallelizable]
    public sealed class MissingItemsPromptTests
    {
        [SetUp]
        public void Reset() => ItemUiContext.Instance = new();

        [Test]
        public void LateCloseOnlyReleasesTheOldPrompt()
        {
            var window = ItemUiContext.Instance;
            var clicks = new List<string>();
            MissingItemsPrompt.Show(new(), () => clicks.Add("old"), _ => clicks.Add("old"));
            var old = window.Current;
            var staleIgnore = window.Ignore;
            var staleBuy = window.Buy;
            MissingItemsPrompt.Show(new(), () => clicks.Add("ignore"), include => clicks.Add($"buy {include}"));
            old.Close();
            staleIgnore();
            staleBuy(true);
            window.Buy(true);
            window.Buy(false);
            window.Ignore();
            window.Current.Close();
            window.Ignore();
            window.Buy(true);
            Assert.That(clicks, Is.EqualTo(new[] { "buy True", "buy False", "ignore" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StoredButtonHandlersReleaseTheCapturedState(bool fail)
        {
            var state = OpenAndClose(fail);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Assert.That(state.IsAlive, Is.False);
            Assert.That(ItemUiContext.Instance.Ignore, Is.Not.Null);
            Assert.That(ItemUiContext.Instance.Buy, Is.Not.Null);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference OpenAndClose(bool fail)
        {
            var state = new object();
            ItemUiContext.Instance.Fail = fail;
            void Open() => MissingItemsPrompt.Show(new(), () => GC.KeepAlive(state), _ => GC.KeepAlive(state));
            if (fail) Assert.Throws<InvalidOperationException>(Open);
            else
            {
                Open();
                ItemUiContext.Instance.Current.Close();
            }
            return new WeakReference(state);
        }
    }
}

namespace Il2CppSystem.Collections.Generic
{
    internal sealed class List<T> { }
}

namespace EFT.UI
{
    // The window retains the button handlers even when it closes or fails to finish opening.
    internal sealed partial class ItemUiContext
    {
        internal static ItemUiContext Instance { get; set; } = new();
        internal Action Ignore = null!;
        internal Action<bool> Buy = null!;
        internal WindowContext Current = null!;
        internal bool Fail;

        internal WindowContext ShowMissingItemsWindow(Il2CppSystem.Collections.Generic.List<InventoryLogic.Item> items,
            object? build, bool canUseAllItems, Action ignore, Action<bool> buy)
        {
            Ignore = ignore;
            Buy = buy;
            if (Fail) throw new InvalidOperationException();
            return Current = new WindowContext();
        }
    }

    internal sealed class WindowContext
    {
        internal event Action? OnClose;
        internal void Close() => OnClose?.Invoke();
    }
}
