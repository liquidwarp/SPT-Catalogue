using System;
using System.IO;
using System.Threading.Tasks;
using EFT.UI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Liquidwarp.Catalogue.Client;

internal sealed class StashDiscardButton
{
    private const string Title = "Discard unlocked items";
    private const string Confirmation = "Discard items you have already unlocked? Lock items you want to keep.";
    private static StashDiscardButton? _current;
    private static Sprite? _broom;
    private static bool _sending;
    private readonly ToggleButton _button;
    private readonly InventoryScreen.InventoryScreenController _controller;
    private DialogWindowContext? _dialog;

    internal static void Bind(InventoryScreen screen, InventoryScreen.InventoryScreenController controller, UIParent lifetime)
    {
        _current?.Close();
        var lockTab = screen._simpleStashPanel._lockModeButton;
        if (lockTab == null) return;
        var action = new StashDiscardButton(lockTab, controller);
        _current = action;
        GearClient.Updated += action.Refresh;
        Settings.ShowStashDiscard.SettingChanged += action.VisibilityChanged;
        lifetime.AddDisposable(destroy: action.Close);
        action.Refresh();
    }

    private StashDiscardButton(ToggleButton lockTab, InventoryScreen.InventoryScreenController controller)
    {
        _controller = controller;
        _button = Object.Instantiate(lockTab, lockTab.transform.parent, false);
        _button.name = Title;
        _button.transform.SetSiblingIndex(lockTab.transform.GetSiblingIndex() + 1);
        // Use the tab's normal face as a momentary button.
        _button.SetValueSilently(false);
        _button.enabled = false;
        if (_broom == null) _broom = LoadBroom();
        _button._image.sprite = _broom;
        // EFT bakes this blue into the Lock sprite and sets opacity on the Image.
        Color32 lockTint = _button._image.color;
        _button._image.color = new Color32(0x63, 0xBC, 0xD0, lockTint.a);
        _button._image.preserveAspect = true;
        _button._image.raycastTarget = false;
        _button._labelOn.GetComponent<Button>().onClick.AddListener(Ask);
        _button.GetComponent<HoverTooltipArea>().SetMessageText(Title, true);
    }

    private static Sprite LoadBroom()
    {
        using var reader = new BinaryReader(typeof(StashDiscardButton).Assembly.GetManifestResourceStream("Broom.png")
            ?? throw new InvalidOperationException("Missing embedded Broom.png."));
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<byte> pixels = reader.ReadBytes((int)reader.BaseStream.Length);
        texture.LoadImage(pixels, markNonReadable: true);
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
    }

    private bool Current() => GearClient.HasEnabledCategories && _current == this && _button != null && _button.transform.parent.gameObject.activeInHierarchy &&
        !_controller.InRaid && !_controller.IsInventoryBlocked && GearClient.ReadyFor(_controller.InventoryController) &&
        NativeIdentity.Same(_controller.Session, ItemUiContext.Instance.Session) &&
        NativeIdentity.Same(_controller.LootItem, _controller.Session.Profile.Inventory.Stash);

    private void VisibilityChanged(object? sender, EventArgs args)
    {
        if (!Settings.ShowStashDiscard.Value) _dialog?.Close();
        Refresh();
    }

    private void Refresh()
    {
        _button.gameObject.SetActive(Settings.ShowStashDiscard.Value && GearClient.HasEnabledCategories);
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
        _button._labelOn.GetComponent<Button>().onClick.RemoveListener(Ask);
        _button.gameObject.SetActive(false);
        Object.Destroy(_button.gameObject);
    }
}
