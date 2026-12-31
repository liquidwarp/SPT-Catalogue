using System;
using System.Collections.Generic;
using EFT.UI;
using UnityEngine;
using Interactions = Il2CppSystem.Collections.Generic.Dictionary<string, EFT.UI.DynamicContextInteraction>;

namespace Liquidwarp.Catalogue.Client;

internal static partial class SupplyMenu
{
    internal sealed record Row(string TemplateId, string Label, Action Select);

    // EFT's AddDynamicInteraction indexes by caption. Its renderer enumerates the values
    // and invokes each row directly, so we can key by template and keep duplicate captions.
    internal static void AddChoice(Interactions entries, string id, string label, Action select) =>
        entries.Add(id, new DynamicContextInteraction(id, label, select, null, null, null));

    internal static void PopulateChoices(Interactions entries, List<Row> rows)
    {
        entries.Clear();
        rows.Sort(static (a, b) =>
        {
            var order = string.Compare(a.Label, b.Label, StringComparison.CurrentCultureIgnoreCase);
            return order != 0 ? order : string.CompareOrdinal(a.TemplateId, b.TemplateId);
        });
        foreach (var row in rows) AddChoice(entries, row.TemplateId, row.Label, row.Select);
    }

    internal static void Present(SimpleContextMenu popup, bool submenu, Action show, Action clear)
    {
        if (!GearClient.Ready) return;
        try
        {
            if (!submenu)
            {
                if (popup.isActiveAndEnabled) popup.Close();
                clear();
            }
            show();
            // Show disposes the previous binding. Only the root owns the shared callbacks.
            if (!submenu) popup.UI.AddDisposable(destroy: clear);
        }
        catch
        {
            clear();
            if (popup != null && popup.isActiveAndEnabled) popup.Close();
            throw;
        }
    }

    internal static void BindColumns(SimpleContextMenu popup, Action arrange)
    {
        var buttons = popup._interactionButtonsContainer;
        arrange();
        buttons.UI.AddDisposable(destroy: () => buttons._onRealRedraw -= Redraw);
        buttons._onRealRedraw += Redraw;

        // A redraw rents a fresh set of buttons without reopening the popup.
        void Redraw()
        {
            if (popup == null || !popup.isActiveAndEnabled) return;
            arrange();
            popup.CorrectPosition();
        }
    }

    internal static void ReturnButtons(Transform container, Transform layout, List<Transform> rows)
    {
        // EFT can return buttons to the pool before our cleanup runs.
        foreach (var row in rows)
            if (row != null && row.IsChildOf(layout)) row.SetParent(container, false);
    }
}
