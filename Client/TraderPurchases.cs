using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

internal sealed class TraderPurchases
{
    internal const string BlockedHint = "Already unlocked\nSpawn it from equipment or modding screens";
    private const string FenceId = "579dc571d53a0658a154fbec";
    private static TraderPurchases? _current;

    internal static Trader? CurrentTrader => _current?.Trader;
    private readonly TraderDealScreen _screen;
    private Trader Trader => _screen._trader;
    private Task? _catalogueRead;
    private Il2CppSystem.Action<ETradeMode>? _modeChanged;

    private TraderPurchases(TraderDealScreen screen) => _screen = screen;

    private sealed class OpenTrader : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(TraderDealScreen), nameof(TraderDealScreen.Show));

        // Set the sale scope before EFT binds its first quote, including at Fence.
        [PatchPrefix]
        private static void Prefix(TraderDealScreen __instance)
        {
            _current?.Close();
            if (!GearClient.OutOfRaid) return;
            _current = new TraderPurchases(__instance);
            __instance.UI.AddDisposable(destroy: _current.Close);
        }

        [PatchPostfix]
        private static void Postfix(InventoryController stashController)
        {
            var shop = _current;
            if (shop == null || stashController == null) return;
            GearClient.Enter(stashController);
            GearClient.Updated += shop.Refresh;
            shop._modeChanged = (System.Action<ETradeMode>)shop.ModeChanged;
            shop._screen.add_OnTradingModeChanged(shop._modeChanged);
            if (shop.Trader.Id != FenceId) shop.WatchRead(GearClient.CurrentRead);
        }
    }

    private static TraderPurchases? BuyTab =>
        Settings.PreventBuying.Value && _current?._catalogueRead != null &&
        _current._screen.TradeMode == ETradeMode.Purchase ? _current : null;

    private bool CanBuy(Item? item) => item != null && _catalogueRead != null &&
        !GearClient.PurchaseNeedsRefresh(item, !_catalogueRead.IsCompleted) && !GearClient.IsOfferUnlocked(item);

    internal static void WaitForAcquisition(Task read)
    {
        if (_current?._catalogueRead != null) _current.WatchRead(read);
    }

    private void WatchRead(Task read)
    {
        _catalogueRead = read;
        Refresh();
        if (!read.IsCompleted) GearClient.Run(FinishRead(read));
    }

    private async Task FinishRead(Task read)
    {
        await read;
        if (_current == this && Trader.CurrentAssortment != null)
            _screen.UpdateDealButton();
    }

    private sealed class Purchase : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(Assortment), nameof(Assortment.Purchase));

        [PatchPrefix]
        private static bool Prefix(Assortment __instance, ref Il2CppSystem.Threading.Tasks.Task<IResult> __result)
        {
            if (BuyTab is not { } shop || !NativeIdentity.Same(__instance, shop.Trader.CurrentAssortment) ||
                shop.CanBuy(__instance.SelectedItem)) return true;
            __result = Il2CppSystem.Threading.Tasks.Task.FromResult<IResult>(new FailedResult("This offer is unavailable."));
            return false;
        }
    }

    private void Close()
    {
        if (_current != this) return;
        _current = null;
        if (_modeChanged == null) return;
        GearClient.Updated -= Refresh;
        _screen.remove_OnTradingModeChanged(_modeChanged);
        _modeChanged = null;
        Repaint();
    }

    private void ModeChanged(ETradeMode mode) => Refresh();

    private void Refresh()
    {
        if (!_screen.isActiveAndEnabled || Trader.CurrentAssortment == null) return;
        Repaint();
        if (_screen.TradeMode == ETradeMode.Sale)
            foreach (var row in _screen._stashGridView.GridItemViews)
                if (row is TradingPlayerItemView view && view.Item != null) view.UpdateScheme();
        _screen.UpdateDealButton();
    }

    private void Repaint()
    {
        var buying = BuyTab == this;
        foreach (var row in _screen._traderGridView.GridItemViews)
        {
            if (!(row is TradingItemView view) || view.Item == null) continue;
            bool wasMarked = view._price.text == GearClient.UnlockedLabel && view._price.gameObject.activeSelf;
            if (wasMarked == (buying && GearClient.IsOfferUnlocked(view.Item))) continue;
            view.UpdateScheme();
        }
    }

    private static bool Marked(TradingItemView view, Assortment assortment) =>
        BuyTab is { } shop && NativeIdentity.Same(view.Container, shop._screen._traderGridView) &&
        NativeIdentity.Same(assortment, shop.Trader.CurrentAssortment) && GearClient.IsOfferUnlocked(view.Item);

    private sealed class Price : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(TradingItemView), nameof(TradingItemView.SetPrice));

        [PatchPostfix]
        private static void Postfix(TradingItemView __instance)
        {
            if (!Marked(__instance, __instance._traderAssortment)) return;
            __instance._currency.gameObject.SetActive(false);
            __instance._schemeIcon.gameObject.SetActive(false);
            __instance._price.text = GearClient.UnlockedLabel;
            __instance._price.gameObject.SetActive(true);
        }
    }

    private sealed class OfferTooltip : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(TradingItemView), nameof(TradingItemView.ShowTooltip));

        [PatchPostfix]
        private static void Postfix(TradingItemView __instance, bool __runOriginal)
        {
            if (!__runOriginal || !Marked(__instance, __instance._traderAssortment)) return;
            // Update the tooltip that EFT opened for this offer.
            if (__instance.ModSlotView)
            {
                __instance.ItemUiContext.Tooltip.SetText(BlockedHint);
                return;
            }
            var tooltip = __instance.ItemUiContext.PriceTooltip;
            tooltip.SetText(BlockedHint);
            tooltip._currencyIcon.gameObject.SetActive(false);
            tooltip._price.text = string.Empty;
        }
    }

    // EFT restores the button's own tooltip whenever it assigns Interactable.
    internal static void SetBlockedHint(DefaultUIButton button)
    {
        var area = button.TooltipArea;
        area.SetMessageText(BlockedHint, rawText: true);
        area.enabled = true;
    }

    private sealed class DealTooltip : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(TraderDealScreen), nameof(TraderDealScreen.UpdateDealButton));

        [PatchPostfix]
        private static void Postfix(TraderDealScreen __instance)
        {
            if (BuyTab is not { } shop || !NativeIdentity.Same(__instance, shop._screen)) return;
            var selected = shop.Trader.CurrentAssortment?.SelectedItem;
            if (shop.CanBuy(selected)) return;
            __instance._dealButton.Interactable = false;
            if (GearClient.IsOfferUnlocked(selected)) SetBlockedHint(__instance._dealButton);
        }
    }

    private sealed class Validate : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(TraderDealScreen), nameof(TraderDealScreen.IsValidDeal));

        [PatchPrefix]
        private static bool Prefix(TraderDealScreen __instance, ref bool withAutoExchange,
            ref AutoExchange.AutoExchangeData? exchangeData, ref bool __result)
        {
            if (BuyTab is not { } shop || !NativeIdentity.Same(__instance, shop._screen)) return true;
            if (shop.CanBuy(shop.Trader.CurrentAssortment?.SelectedItem)) return true;
            withAutoExchange = false;
            exchangeData = default;
            __result = false;
            return false;
        }
    }

    private sealed class Exchange : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(AutoExchange), nameof(AutoExchange.ExchangeCurrency));

        [PatchPrefix]
        private static bool Prefix(AutoExchange __instance, ref Il2CppSystem.Threading.Tasks.Task<bool> __result)
        {
            if (BuyTab is not { } shop || !NativeIdentity.Same(__instance, shop._screen._autoExchange) ||
                shop.CanBuy(shop.Trader.CurrentAssortment?.SelectedItem)) return true;
            __result = Il2CppSystem.Threading.Tasks.Task.FromResult(false);
            return false;
        }
    }
}
