using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Il2CppSystem.Threading.Tasks;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Ragfair;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.Catalogue.Client;

internal sealed class FleaPurchases : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(RagfairScreen), nameof(RagfairScreen.Show));

    private static AutoExchange? _exchange;
    private static HandoverRagfairMoneyWindow? _moneyWindow;

    [PatchPostfix]
    private static void Postfix(RagfairScreen __instance, InventoryController inventoryController)
    {
        GearClient.Enter(inventoryController);
        _exchange = __instance._autoExchange;
        _moneyWindow = __instance._handoverMoneyWindow;

        void Refresh()
        {
            foreach (var row in __instance.GetComponentsInChildren<OfferView>())
                if (row.Offer != null) row.AvailableOfferStatus();
        }
        void SettingChanged(object? sender, EventArgs args) => Refresh();
        GearClient.Updated += Refresh;
        Settings.PreventFleaBuying.SettingChanged += SettingChanged;
        __instance.UI.AddDisposable(destroy: () =>
        {
            GearClient.Updated -= Refresh;
            Settings.PreventFleaBuying.SettingChanged -= SettingChanged;
            _exchange = null;
            _moneyWindow = null;
            Button.RestoreAll();
        });
        Refresh();
    }

    // Only the purchase button belongs to this restriction. The row, price and inspect action stay usable.
    private sealed class Button : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(OfferView), nameof(OfferView.AvailableOfferStatus));

        private sealed class Caption
        {
            internal readonly string Text;
            internal readonly bool Raw;
            internal Caption(DefaultUIButton button) => (Text, Raw) = (button.HeaderText, button._rawText);
        }

        // Keep the wrapper alive for as long as the native button displays our caption.
        private static readonly Dictionary<DefaultUIButton, Caption> Marked = new();

        internal static void RestoreAll()
        {
            foreach (var pair in Marked)
                if (pair.Key != null) Restore(pair.Key, pair.Value);
            Marked.Clear();
        }

        private static void Restore(DefaultUIButton button, Caption previous)
        {
            button.SetText(previous.Text, button.HeaderSize, previous.Raw);
            button.Interactable = true;
        }

        [PatchPostfix]
        private static void Postfix(OfferView __instance)
        {
            if (_exchange == null) return;
            var button = __instance._purchaseButton;
            UpdateButton(button, button.gameObject.activeSelf ? __instance.Offer?.Item : null);
        }

        private static void UpdateButton(DefaultUIButton button, Item? availableItem)
        {
            var blocked = Settings.PreventFleaBuying.Value && GearClient.IsOfferUnlocked(availableItem);
            if (Marked.TryGetValue(button, out var previous))
            {
                if (blocked) return;
                Restore(button, previous);
                Marked.Remove(button);
            }
            else if (blocked && button.Interactable)
            {
                Marked.Add(button, new Caption(button));
                button.SetRawText(GearClient.UnlockedLabel, button.HeaderSize);
                button.Interactable = false;
                TraderPurchases.SetBlockedHint(button);
            }
        }
    }

    private static bool CanPurchase(IEnumerable<IExchangeable> offers)
    {
        if (!Settings.PreventFleaBuying.Value) return true;
        var readPending = !GearClient.CurrentRead.IsCompleted;
        foreach (var offer in offers)
        {
            var item = offer.Item;
            if (GearClient.PurchaseNeedsRefresh(item, readPending))
            {
                GearClient.Warn("Updating the gear catalogue. Try the purchase again.");
                return false;
            }
            if (!GearClient.IsOfferUnlocked(item)) continue;
            var listing = offer.TryCast<Offer>() is { } fleaOffer ? $"Offer #{fleaOffer.IntId}" : "The selected offer";
            GearClient.Warn($"{listing} contains gear you can already spawn. Remove the offer to continue.");
            return false;
        }
        return true;
    }

    private sealed class OpenPurchase : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(RagfairScreen), nameof(RagfairScreen.OfferPurchaseHandler));

        [PatchPrefix]
        private static bool Prefix(Il2CppSystem.Collections.Generic.Dictionary<IExchangeable, int> offers) => CanPurchase(offers.Keys);
    }

    private sealed class FleaExchange : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(AutoExchange), nameof(AutoExchange.ExchangeCurrency));

        [PatchPrefix]
        private static bool Prefix(AutoExchange __instance, ref Task<bool> __result)
        {
            if (!NativeIdentity.Same(__instance, _exchange) || _moneyWindow == null || CanPurchase(_moneyWindow.Goods.Keys)) return true;
            __result = Task.FromResult(false);
            return false;
        }
    }

    private sealed class FleaPurchase : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(RagfairScreen), nameof(RagfairScreen.PerformPurchase));

        [PatchPrefix]
        private static bool Prefix(CommoditiesToPurchase newPurchases, ref Task __result)
        {
            if (CanPurchase(newPurchases.Select(line => line.Exchangeable))) return true;
            __result = Task.CompletedTask;
            return false;
        }
    }
}
