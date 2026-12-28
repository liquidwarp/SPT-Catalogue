using System;
using EFT.InventoryLogic;
using EFT.UI;

namespace Liquidwarp.Catalogue.Client;

// EFT keeps the last two button delegates on its reusable window after Close.
// Each prompt owns its actions so a late close cannot clear a newer prompt.
internal sealed class MissingItemsPrompt(Action ignore, Action<bool> buy)
{
    private Action? _ignore = ignore;
    private Action<bool>? _buy = buy;

    internal static void Show(Il2CppSystem.Collections.Generic.List<Item> items, Action ignore, Action<bool> buy)
    {
        var prompt = new MissingItemsPrompt(ignore, buy);
        try
        {
            var context = ItemUiContext.Instance.ShowMissingItemsWindow(items, null, false,
                (Action)prompt.Ignore, (Action<bool>)prompt.Buy);
            context.OnClose += prompt.Release;
        }
        catch
        {
            // Show can fail after EFT has already stored the callbacks.
            prompt.Release();
            throw;
        }
    }

    private void Ignore() => _ignore?.Invoke();
    private void Buy(bool includeParts) => _buy?.Invoke(includeParts);

    private void Release()
    {
        _ignore = null;
        _buy = null;
    }
}
