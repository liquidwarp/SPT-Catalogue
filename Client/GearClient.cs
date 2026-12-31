using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Screens;
using EFT.UI.WeaponModding;
using Il2CppInterop.Runtime.InteropTypes;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTushonka.Common.Http;

namespace Liquidwarp.Catalogue.Client;

internal static partial class GearClient
{
    private sealed class Envelope
    {
        [JsonPropertyName("err")] public int Error { get; set; }
        [JsonPropertyName("errmsg")] public string? Message { get; set; }
        [JsonPropertyName("data")] public CatalogueResponse? Data { get; set; }
    }

    internal const string UnlockedLabel = "NLCKD";
    internal static readonly HashSet<string> Unlocked = new HashSet<string>();
    internal static Dictionary<string, WeaponBuildPart[]> WeaponBuilds { get; private set; } = new();
    internal static InventoryController? Inventory { get; private set; }
    internal static event Action? Updated;
    private static IEftSession? _session;
    private static InventoryController? _menuInventory;
    private static bool _readQueued;
    private static bool _flushMail;
    private static Task? _debugChange;
    internal static IEftSession? DebugSession =>
        Ready && _session?.Profile != null && (_debugChange == null || _debugChange.IsCompleted) &&
        Singleton<ClientApplication<IEftSession>>.Instantiated &&
        NativeIdentity.Same(_session, Singleton<ClientApplication<IEftSession>>.Instance.GetClientBackEndSession()) ? _session : null;
    private static int _revision = -1;
    private static SpawnSession? _requests;
    private static DiscardReceipt? _pendingDiscard;
    private static Task? _loading;
    internal static Task CurrentRead => _loading ?? Task.CompletedTask;
    internal static bool OutOfRaid => !(Singleton<AbstractGame>.Instantiated && Singleton<AbstractGame>.Instance.InRaid);
    internal static bool ReadyFor(InventoryController? inventory) => inventory != null && Ready && NativeIdentity.Same(Inventory, inventory);

    internal static void Enter(InventoryController? inventory, bool bindMenuInventory = false)
    {
        if (!OutOfRaid || !Singleton<ClientApplication<IEftSession>>.Instantiated)
        {
            if (bindMenuInventory) WatchMenuInventory(null);
            return;
        }
        var session = Singleton<ClientApplication<IEftSession>>.Instance.GetClientBackEndSession();
        if (!NativeIdentity.Same(session, _session))
        {
            WatchMenuInventory(null);
            _session = session;
            _revision = -1;
            _requests = new SpawnSession();
            _pendingDiscard = null;
            Unlocked.Clear();
            WeaponBuilds.Clear();
            PreviewRows.Reset();
            _loading = null;
            ItemUnlockTab.RefreshVisible();
        }
        Inventory = inventory;
        if (bindMenuInventory && session != null && !NativeIdentity.Same(_menuInventory, inventory))
            WatchMenuInventory(inventory);
        // A read already in flight may predate this screen opening or belong to a retired controller.
        if (inventory != null && session != null && !CurrentRead.IsCompleted) QueueRefresh(flushMail: false);
        else Refresh();
    }

    internal static void LeaveMenu(InventoryController inventory)
    {
        if (NativeIdentity.Same(_menuInventory, inventory)) WatchMenuInventory(null);
        if (NativeIdentity.Same(Inventory, inventory)) Inventory = null;
    }

    private static void WatchMenuInventory(InventoryController? inventory)
    {
        if (_menuInventory != null)
        {
            _menuInventory.AddItemEvent -= ItemAdded;
            _menuInventory.RefreshItemEvent -= StackChanged;
            EftScreenManager.Instance.OnScreenChanged -= ScreenChanged;
            Updated -= RefreshEditBuild;
        }
        _menuInventory = inventory;
        _readQueued = _flushMail = false;
        if (inventory != null)
        {
            inventory.AddItemEvent += ItemAdded;
            inventory.RefreshItemEvent += StackChanged;
            EftScreenManager.Instance.OnScreenChanged += ScreenChanged;
            Updated += RefreshEditBuild;
        }
    }

    private static bool InMailTransfer =>
        EftScreenManager.Instance.CurrentScreenController.TryCast<TransferItemsScreen.TransferItemsScreenController>() is { } transfer &&
        NativeIdentity.Same(transfer.InventoryController, _menuInventory);

    private static void ScreenChanged(EEftScreenType screen)
    {
        if (!OutOfRaid) return;
        var controller = (Il2CppObjectBase)EftScreenManager.Instance.CurrentScreenController;
        switch (screen)
        {
            case EEftScreenType.WeaponModding when controller?.TryCast<WeaponModdingScreen.WeaponModdingScreenController>() is { } live:
                Enter(live.InventoryController);
                break;
            case EEftScreenType.EditBuild when controller?.TryCast<EditBuildScreen.EditBuildScreenController>() is { } editor:
                Enter(editor.InventoryController);
                break;
            case EEftScreenType.TransferItems when controller?.TryCast<TransferItemsScreen.TransferItemsScreenController>() is { } transfer &&
                NativeIdentity.Same(transfer.InventoryController, _menuInventory):
                Enter(_menuInventory);
                break;
        }
    }

    private static void RefreshEditBuild()
    {
        if (EftScreenManager.Instance.CurrentScreenController.TryCast<EditBuildScreen.EditBuildScreenController>() is { Closed: false } editor &&
            ReadyFor(editor.InventoryController) && editor.Screen != null && editor.Screen.isActiveAndEnabled)
        {
            editor.Screen.CheckForVitalParts();
            EditBuildCarts.RefreshVisible(editor.Screen);
        }
    }

    // Unpacking or buying rounds can change an existing stack without adding an item.
    private static void StackChanged(RefreshItemEventArgs change)
    {
        if (change.Item is Ammo ammo && Supplies.Owned(ammo) && !IsUnlocked(ammo))
            QueueRefresh(flushMail: true);
    }

    private static void ItemAdded(AddItemEventArgs change)
    {
        if (change.Status != CommandStatus.Succeed || !OutOfRaid || !AcquisitionMayUnlock(change.Item)) return;
        // Mail moves and unpacking can be predicted before the queued action reaches SPT.
        QueueRefresh(change.Item is Ammo || InMailTransfer);
    }

    private static void QueueRefresh(bool flushMail)
    {
        if (_session == null) return;
        _flushMail |= flushMail;
        if (_readQueued) return;
        _readQueued = true;
        _loading = ReadAfterPending(_session, _menuInventory, CurrentRead);
        TraderPurchases.WaitForAcquisition(_loading);
    }

    internal static void Refresh()
    {
        if (_session == null || !OutOfRaid || !CurrentRead.IsCompleted) return;
        _loading = RefreshAsync(_session);
    }

    internal static void ChangeCatalogue(IEftSession session, bool reset)
    {
        if (session == null || !NativeIdentity.Same(session, DebugSession)) return;
        _loading = _debugChange = ChangeCatalogueAsync(session, reset, CurrentRead);
    }

    private static async Task ChangeCatalogueAsync(IEftSession session, bool reset, Task previous)
    {
        try
        {
            await previous;
            if (!OutOfRaid || !NativeIdentity.Same(session, _session)) return;
            // A reset can revoke a visible choice even if its acknowledgement or refresh is lost.
            if (reset) _revision = -1;
            var result = await SendOperation(session, GearProtocol.DebugCommand(reset));
            if (!result.Succeed) throw new InvalidOperationException(result.Error);
            await ReadAndApply(session);
            if (NativeIdentity.Same(session, _session))
                NotificationManager.DisplayMessageNotification($"Catalogue updated. {Unlocked.Count} gear models available.");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning(ex);
            if (NativeIdentity.Same(session, _session)) Warn("Could not confirm the catalogue update. Reopen the stash to refresh.");
        }
    }

    private static async Task ReadAfterPending(IEftSession session, InventoryController? inventory, Task previous)
    {
        await previous;
        // A mail add can join while the previous read is pending. Let its move reach EFT's queue before flushing.
        await Task.Yield();
        if (!NativeIdentity.Same(session, _session) || !NativeIdentity.Same(inventory, _menuInventory)) return;
        var flush = _flushMail;
        _readQueued = _flushMail = false;
        if (OutOfRaid) await RefreshAsync(session, flush ? inventory : null);
    }

    internal static async Task<bool> EnsureCatalogue(InventoryController inventory)
    {
        if (!OutOfRaid) return false;
        if (!ReadyFor(inventory) && (!NativeIdentity.Same(Inventory, inventory) || CurrentRead.IsCompleted)) Enter(inventory);
        await CurrentRead;
        return ReadyFor(inventory);
    }

    // A known revision omits the template lists. Receipts and quest progress are still current.
    private static async Task RefreshAsync(IEftSession session, InventoryController? mailInventory = null)
    {
        try
        {
            if (mailInventory != null)
            {
                var result = await session.FlushOperationQueue().AsManaged();
                if (result.Failed || !NativeIdentity.Same(session, _session) || !NativeIdentity.Same(mailInventory, _menuInventory) || !OutOfRaid)
                    return;
            }
            await ReadAndApply(session);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning($"Could not refresh unlocked gear: {ex.Message}");
        }
    }

    private static async Task ReadAndApply(IEftSession session)
    {
        var data = await Fetch(GearProtocol.Catalogue, _revision);
        if (!NativeIdentity.Same(session, _session) || _requests == null) return;
        _requests.Resume(data.Receipt.Sequence);
        if (_revision == data.Revision) return;
        var pmc = session.Profile;
        var scav = session.ProfileOfPet;
        foreach (MongoID id in data.Examined)
        {
            if (pmc != null && !pmc.Examined(id)) pmc.LearnInEncyclopedia(id);
            if (scav != null && !scav.Examined(id)) scav.LearnInEncyclopedia(id);
        }
        Unlocked.Clear();
        foreach (var id in data.Templates) Unlocked.Add(id);
        WeaponBuilds = data.WeaponBuilds;
        _revision = data.Revision;
        Updated?.Invoke();
    }

    private static async Task<CatalogueResponse> Fetch(string path, int knownRevision = -1)
    {
        var json = knownRevision < 0
            ? await RequestHandler.GetJsonAsync(path)
            : await RequestHandler.PostJsonAsync(path, JsonSerializer.Serialize(new { knownRevision }));
        var reply = JsonSerializer.Deserialize<Envelope>(json);
        if (reply?.Data == null || reply.Error != 0)
            throw new InvalidOperationException(reply?.Message ?? "The gear catalogue server did not respond.");
        return reply.Data;
    }

    internal static void Warn(string message) => NotificationManager.DisplayWarningNotification(message);

    private static Task<IResult> SendOperation(IEftSession session, string command)
    {
        var completion = new TaskCompletionSource<IResult>();
        var payload = Newtonsoft.Json.Linq.JObject.Parse(command);
        session.SendOperationRightNow(payload, (Action<IResult>)(result => completion.TrySetResult(result)));
        return completion.Task;
    }

    internal static async void Run(Task operation)
    {
        try { await operation; }
        catch (Exception ex)
        {
            Plugin.Log.LogError(ex);
            Warn("Gear action could not finish. Any issued items are in your stash.");
        }
    }

    internal static async Task<List<Item>?> Spawn(IReadOnlyList<SpawnLine> lines)
    {
        var session = _session;
        var inventory = Inventory;
        bool Current() => NativeIdentity.Same(session, _session) && ReadyFor(inventory);
        if (session == null || inventory == null || !Current()) return null;
        try
        {
            await CurrentRead;
            if (!Current() || _requests == null) return null;
            async Task<string> Send(long sequence, IReadOnlyList<SpawnLine> request)
            {
                // Receipt recovery can span a session change, raid start, or catalogue reset.
                if (!Current())
                    throw new SpawnNotice("Reopen your stash to request gear.");
                return (await SendOperation(session, GearProtocol.SpawnCommand(sequence, request))).Error;
            }
            var receipt = await _requests.Issue(lines, Unlocked, Send, async () => (await Fetch(GearProtocol.Receipt)).Receipt);
            if (!Current()) return null;
            var found = new Dictionary<string, Item>();
            var scope = lines is [{ Target: not null }] ? EPlayerItems.Stash | EPlayerItems.Equipment : EPlayerItems.Stash;
            foreach (var item in inventory.Inventory.GetPlayerItems(scope))
                found[item.Id] = item;
            var roots = new List<Item>(receipt.RootIds.Length);
            foreach (var id in receipt.RootIds)
            {
                if (!found.TryGetValue(id, out var item))
                {
                    Warn("Gear was issued. Reopen the profile to synchronize inventory.");
                    return null;
                }
                roots.Add(item);
            }
            return roots;
        }
        catch (SpawnNotice notice) { Warn(notice.Message); return null; }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning(ex);
            Warn("Could not confirm the spawn. The next attempt will check your last receipt.");
            return null;
        }
    }

    internal static async Task Discard(IEftSession session, InventoryController inventory, Func<bool> screenCurrent)
    {
        bool Current() => NativeIdentity.Same(session, _session) && ReadyFor(inventory);
        async Task<DiscardReceipt> Read() => (await Fetch(GearProtocol.Receipt)).Discard ??
            throw new InvalidOperationException("The server did not return a stash cleanup receipt.");
        async Task<string> Send(DiscardReceipt request)
        {
            return (await SendOperation(session, GearProtocol.DiscardCommand(request))).Error;
        }

        var receipt = await Read();
        if (!Current() || !screenCurrent()) return;
        var pending = _pendingDiscard;
        string? error = null;
        if (pending == null)
        {
            pending = _pendingDiscard = new DiscardReceipt { Sequence = checked(receipt.Sequence + 1),
                RequestId = Guid.NewGuid().ToString("N") };
            try { error = await Send(pending); }
            catch (Exception ex) { Plugin.Log.LogWarning(ex); }
            if (!Current()) return;
            receipt = await Read();
        }
        if (!Current()) return;
        if (receipt.Sequence != pending.Sequence || receipt.RequestId != pending.RequestId)
        {
            _pendingDiscard = null;
            throw new InvalidOperationException(string.IsNullOrEmpty(error) ? "Check the stash before trying again." : error);
        }
        // A lost response can leave both the deleted gear and its returned ammo out of sync.
        var deleted = new HashSet<string>(receipt.RootIds);
        var returned = new HashSet<string>(receipt.AmmoIds);
        bool NeedsSync()
        {
            if (deleted.Count == 0) return false;
            var stale = false;
            var present = 0;
            foreach (var item in inventory.Inventory.GetPlayerItems(EPlayerItems.All))
            {
                var id = item.Id;
                if (deleted.Contains(id)) stale = true;
                if (returned.Contains(id)) present++;
            }
            if (!stale && present == returned.Count) return false;
            // Replaying a partial addition would try to add an existing stack twice.
            if (present > 0) throw new InvalidOperationException("Reload the profile to synchronize the inventory.");
            return true;
        }
        if (NeedsSync())
        {
            await Send(pending);
            if (!Current()) return;
            if (NeedsSync()) throw new InvalidOperationException("Reload the profile to synchronize the inventory.");
        }
        _pendingDiscard = null;
        var count = receipt.RootIds.Length;
        NotificationManager.DisplayMessageNotification(count == 1 ? "Discarded 1 item" : $"Discarded {count} items");
    }

    internal static Task<List<Item>?> One(string template) =>
        Spawn(new[] { new SpawnLine { TemplateId = template, Quantity = 1 } });
}
