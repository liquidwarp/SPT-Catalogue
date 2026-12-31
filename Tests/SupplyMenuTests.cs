using EFT.UI;
using Liquidwarp.Catalogue.Client;
using NUnit.Framework;
using UnityEngine;
using Interactions = Il2CppSystem.Collections.Generic.Dictionary<string, EFT.UI.DynamicContextInteraction>;

namespace Liquidwarp.Catalogue.Tests
{
    [NonParallelizable]
    public sealed class SupplyMenuTests
    {
        [Test]
        public void IdenticalLabelsKeepSeparateKeysAndActionsAcrossRedraws()
        {
            const string label = "Bottle of Tarkovskaya vodka";
            var entries = new Interactions();
            var selected = new List<string>();
            List<SupplyMenu.Row> rows =
            [
                new("second", label, () => selected.Add("second")),
                new("first", label, () => selected.Add("first"))
            ];
            SupplyMenu.PopulateChoices(entries, rows);
            SupplyMenu.PopulateChoices(entries, rows);
            Assert.That(entries.Keys, Is.EqualTo(new[] { "first", "second" }));
            Assert.That(entries.Values.Select(row => row.Id), Is.EqualTo(entries.Keys));
            Assert.That(entries.Values.Select(row => row.Key), Is.EqualTo(new[] { label, label }));
            Assert.That(selected, Is.Empty);
            entries["second"].Execute();
            entries["first"].Execute();
            Assert.That(selected, Is.EqualTo(new[] { "second", "first" }));
        }

        [TestCase("population")]
        [TestCase("show")]
        [TestCase("registration")]
        [TestCase("hover")]
        public void FailedMenuCanReopenWithoutStaleRows(string failure)
        {
            var popup = new SimpleContextMenu();
            var rows = new Interactions();
            void Show()
            {
                SupplyMenu.AddChoice(rows, "kit", "First aid", () => { });
                if (failure == "population") throw new InvalidOperationException();
                popup.isActiveAndEnabled = true;
                if (failure == "show") throw new InvalidOperationException();
            }
            popup.UI.Fail = failure == "registration";
            var hover = failure == "hover";
            if (hover) SupplyMenu.Present(popup, false, Show, rows.Clear);
            Action open = hover ? () => throw new InvalidOperationException() : Show;
            Assert.Throws<InvalidOperationException>(() => SupplyMenu.Present(popup, hover, open, rows.Clear));
            Assert.That(rows, Is.Empty);
            Assert.That(popup.isActiveAndEnabled, Is.False);
            popup.UI.Fail = false;
            SupplyMenu.AddChoice(rows, "kit", "Stale", () => { });
            SupplyMenu.Present(popup, false, () => SupplyMenu.AddChoice(rows, "kit", "Fresh", () => { }), rows.Clear);
            Assert.That(rows["kit"].Key, Is.EqualTo("Fresh"));
            popup.Close();
            Assert.That(rows, Is.Empty);
        }

        [Test]
        public void RedrawRestoresOnlyOurButtonsAndCloseStopsRearranging()
        {
            var popup = new SimpleContextMenu { isActiveAndEnabled = true };
            var buttons = popup._interactionButtonsContainer;
            var container = new Transform();
            var pool = new Transform();
            var first = new Transform();
            var second = new Transform();
            int draws = 0;
            SupplyMenu.BindColumns(popup, () =>
            {
                var layout = new Transform();
                var column = new Transform(layout);
                var row = ++draws == 1 ? first : second;
                row.SetParent(column, false);
                var rented = new Transform(column);
                buttons._redrawBinder.AddDisposable(destroy: () =>
                {
                    SupplyMenu.ReturnButtons(container, layout, [row, rented]);
                    Assert.That(rented.Parent, Is.SameAs(pool));
                });
                rented.SetParent(pool, false);
            });
            buttons.Redraw();
            Assert.That(first.Parent, Is.SameAs(container));
            Assert.That(popup.Repositions, Is.EqualTo(1));
            popup.Close();
            Assert.That(second.Parent, Is.SameAs(container));
            popup.isActiveAndEnabled = true;
            buttons.Redraw();
            Assert.That(draws, Is.EqualTo(2));
        }
    }
}

namespace Il2CppSystem.Collections.Generic
{
    internal sealed class Dictionary<TKey, TValue> : System.Collections.Generic.Dictionary<TKey, TValue> where TKey : notnull;
}

namespace EFT.UI
{
    internal sealed record DynamicContextInteraction(string Id, string Key, Action Callback, object? Icon, object? Button, string? Error)
    {
        internal void Execute() => Callback();
    }

    internal sealed class SimpleContextMenu
    {
        internal bool isActiveAndEnabled;
        internal MenuLifetime UI { get; } = new();
        internal InteractionButtonsContainer _interactionButtonsContainer { get; } = new();
        internal int Repositions;
        internal void CorrectPosition() => Repositions++;
        internal void Close()
        {
            isActiveAndEnabled = false;
            _interactionButtonsContainer._redrawBinder.Dispose();
            _interactionButtonsContainer.UI.Dispose();
            UI.Dispose();
        }
    }

    internal sealed class InteractionButtonsContainer
    {
        internal MenuLifetime UI { get; } = new();
        internal MenuLifetime _redrawBinder { get; } = new();
        internal event Action? _onRealRedraw;
        internal void Redraw()
        {
            _redrawBinder.Dispose();
            _onRealRedraw?.Invoke();
        }
    }

    internal sealed class MenuLifetime
    {
        internal bool Fail;
        private Action? _destroy;
        internal void AddDisposable(Action destroy)
        {
            if (Fail) throw new InvalidOperationException();
            _destroy += destroy;
        }
        internal void Dispose()
        {
            _destroy?.Invoke();
            _destroy = null;
        }
    }
}

namespace UnityEngine
{
    internal sealed class Transform(Transform? parent = null)
    {
        internal Transform? Parent { get; private set; } = parent;
        internal void SetParent(Transform value, bool worldPositionStays) => Parent = value;
        internal bool IsChildOf(Transform ancestor) => this == ancestor || Parent?.IsChildOf(ancestor) == true;
    }
}
