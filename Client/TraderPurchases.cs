using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;

namespace Liquidwarp.Lootprint.Client;

[HarmonyPatch(typeof(TraderDealScreen), nameof(TraderDealScreen.Show))]
internal sealed class TraderPurchases
{
    private const string FenceId = "579dc571d53a0658a154fbec";
    private static TraderPurchases _current;
    private static readonly AccessTools.FieldRef<TraderDealScreen, Trader> ScreenTrader =
        AccessTools.FieldRefAccess<TraderDealScreen, Trader>("_trader");
    private static readonly AccessTools.FieldRef<TraderDealScreen, AutoExchange> ScreenExchange =
        AccessTools.FieldRefAccess<TraderDealScreen, AutoExchange>("_autoExchange");
    internal static Trader CurrentTrader => _current?.Trader;
    private readonly TraderDealScreen _screen;
    private Trader Trader => ScreenTrader(_screen);
    private Task _catalogueRead;
    private SelectorRefresh _watcher;

    private TraderPurchases(TraderDealScreen screen) => _screen = screen;

    // Set the sale scope before EFT binds its first quote, including at Fence.
    private static void Prefix(TraderDealScreen __instance, UIParent ___UI)
    {
        _current?.Close();
        if (!GearClient.OutOfRaid) return;
        _current = new TraderPurchases(__instance);
        ___UI.AddDisposable(_current.Close);
    }

    private static void Postfix(InventoryController stashController)
    {
        var shop = _current;
        if (shop == null || stashController == null) return;
        GearClient.Enter(stashController);
        shop._watcher = SelectorRefresh.Watch(shop._screen.gameObject, shop.Refresh);
        shop._screen.OnTradingModeChanged += shop.ModeChanged;
        if (shop.Trader.Id != FenceId) shop.WatchRead(GearClient.CurrentRead);
    }

    private static TraderPurchases BuyTab =>
        Settings.PreventBuying.Value && _current?._catalogueRead != null &&
        _current._screen.TradeMode == ETradeMode.Purchase ? _current : null;

    private static bool Unlocked(Item offered) => GearClient.Ready && GearClient.IsUnlocked(offered) &&
        GearClient.LockedAttachments(offered, firstOnly: true) == 0;

    private bool CanBuy(Item item) => item != null && _catalogueRead.IsCompleted && !Unlocked(item);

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

    [HarmonyPatch(typeof(Assortment), nameof(Assortment.Purchase))]
    private static class Purchase
    {
        private static bool Prefix(Assortment __instance, ref Task<IResult> __result)
        {
            if (BuyTab is not { } shop || !ReferenceEquals(__instance, shop.Trader.CurrentAssortment) ||
                shop.CanBuy(__instance.SelectedItem)) return true;
            __result = Task.FromResult<IResult>(new FailedResult("This offer is unavailable."));
            return false;
        }
    }

    private void Close()
    {
        if (_current != this) return;
        _current = null;
        if (_watcher == null) return;
        _screen.OnTradingModeChanged -= ModeChanged;
        _watcher.StopWatching();
        Repaint();
    }

    private void ModeChanged(ETradeMode mode) => Refresh();

    private void Refresh()
    {
        if (Trader.CurrentAssortment == null) return;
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
            if (wasMarked == (buying && Unlocked(view.Item))) continue;
            view.UpdateScheme();
        }
    }

    private static bool Marked(TradingItemView view, Assortment assortment) =>
        BuyTab is { } shop && ReferenceEquals(view.Container, shop._screen._traderGridView) &&
        ReferenceEquals(assortment, shop.Trader.CurrentAssortment) && Unlocked(view.Item);

    [HarmonyPatch(typeof(TradingItemView), nameof(TradingItemView.SetPrice))]
    private static class Price
    {
        private static void Postfix(TradingItemView __instance, Assortment ____traderAssortment)
        {
            if (!Marked(__instance, ____traderAssortment)) return;
            __instance._currency.gameObject.SetActive(false);
            __instance._schemeIcon.gameObject.SetActive(false);
            __instance._price.text = GearClient.UnlockedLabel;
            __instance._price.gameObject.SetActive(true);
        }
    }

    [HarmonyPatch(typeof(TraderDealScreen), nameof(TraderDealScreen.IsValidDeal))]
    private static class Validate
    {
        private static bool Prefix(TraderDealScreen __instance, ref bool withAutoExchange,
            ref AutoExchange.AutoExchangeData exchangeData, ref bool __result)
        {
            if (BuyTab is not { } shop || !ReferenceEquals(__instance, shop._screen)) return true;
            if (shop.CanBuy(shop.Trader.CurrentAssortment?.SelectedItem)) return true;
            withAutoExchange = false;
            exchangeData = default;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(AutoExchange), nameof(AutoExchange.ExchangeCurrency))]
    private static class Exchange
    {
        private static bool Prefix(AutoExchange __instance, ref Task<bool> __result)
        {
            if (BuyTab is not { } shop || !ReferenceEquals(__instance, ScreenExchange(shop._screen)) ||
                shop.CanBuy(shop.Trader.CurrentAssortment?.SelectedItem)) return true;
            __result = Task.FromResult(false);
            return false;
        }
    }
}
