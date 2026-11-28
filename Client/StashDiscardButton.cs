using System;
using System.Threading.Tasks;
using EFT.UI;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Liquidwarp.BottomlessRack.Client;

internal sealed class StashDiscardButton : ITextPreprocessor
{
    private const string Title = "Discard unlocked gear";
    private const string Confirmation = "This will discard all gear that you have unlocked and can spawn again for free on the equipment, modding and preset views. Are you sure?";
    private static StashDiscardButton _current;
    private static bool _sending;
    private readonly DefaultUIButton _button;
    private readonly InventoryScreen.InventoryScreenController _controller;
    private DialogWindowContext _dialog;

    internal static void Bind(InventoryScreen screen, InventoryScreen.InventoryScreenController controller, UIParent lifetime)
    {
        _current?.Close();
        var action = new StashDiscardButton(screen, controller);
        _current = action;
        GearClient.Updated += action.Refresh;
        Settings.ShowStashDiscard.SettingChanged += action.VisibilityChanged;
        lifetime.AddDisposable(action.Close);
        action.Refresh();
    }

    private StashDiscardButton(InventoryScreen screen, InventoryScreen.InventoryScreenController controller)
    {
        _controller = controller;
        var panel = screen._simpleStashPanel;
        var title = panel._simpleGridName;
        var anchor = title != null ? title.transform : panel._header.transform;
        _button = Object.Instantiate(screen._backButton, anchor, false);
        _button.name = Title;
        _button.OnClick.RemoveAllListeners();
        _button.SetIcon(null, null);
        // DefaultUIButton uppercases the label each time its tab becomes visible.
        _button._headerLabel.textPreprocessor = this;
        _button.SetText(Title, 16, true);
        var rect = (RectTransform)_button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 0.5f);
        rect.sizeDelta = new Vector2(190, 30);
        rect.anchoredPosition = new Vector2(title != null ? title.preferredWidth + 12 : 80, 0);
        _button.OnClick.AddListener(Ask);
    }

    string ITextPreprocessor.PreprocessText(string text) => Title;

    private bool Current() => _current == this && _button != null && _button.transform.parent.gameObject.activeInHierarchy &&
        !_controller.InRaid && !_controller.IsInventoryBlocked && GearClient.ReadyFor(_controller.InventoryController) &&
        ReferenceEquals(_controller.Session, ItemUiContext.Instance.Session) &&
        ReferenceEquals(_controller.LootItem, _controller.Session.Profile.Inventory.Stash);

    private void VisibilityChanged(object sender, EventArgs args)
    {
        if (!Settings.ShowStashDiscard.Value) _dialog?.Close();
        Refresh();
    }

    private void Refresh()
    {
        _button.gameObject.SetActive(Settings.ShowStashDiscard.Value);
        _button.Interactable = !_sending && _dialog == null && GearClient.ReadyFor(_controller.InventoryController);
    }

    private void Ask()
    {
        if (!Settings.ShowStashDiscard.Value || !Current() || _sending || _dialog != null) return;
        _dialog = ItemUiContext.Instance.ShowMessageWindow(Confirmation, () => GearClient.Run(Confirm()), () => { },
            caption: Title, forceShow: true);
        _dialog.OnClose += DialogClosed;
        Refresh();
    }

    private void DialogClosed()
    {
        _dialog = null;
        if (_current == this) Refresh();
    }

    private async Task Confirm()
    {
        if (!Settings.ShowStashDiscard.Value || !Current() || _sending) return;
        _sending = true;
        Refresh();
        try { await GearClient.Discard(_controller.Session, _controller.InventoryController, Current); }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning(ex);
            if (GearClient.ReadyFor(_controller.InventoryController))
                GearClient.Warn("Could not confirm stash cleanup. " + ex.Message);
        }
        finally
        {
            _sending = false;
            _current?.Refresh();
        }
    }

    private void Close()
    {
        if (_current != this) return;
        _current = null;
        GearClient.Updated -= Refresh;
        Settings.ShowStashDiscard.SettingChanged -= VisibilityChanged;
        _dialog?.Close();
        _button.gameObject.SetActive(false);
        Object.Destroy(_button.gameObject);
    }
}
