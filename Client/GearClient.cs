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
using Newtonsoft.Json;
using SPT.Common.Http;

namespace Liquidwarp.Catalogue.Client;

internal static class GearClient
{
    private sealed class Envelope
    {
        [JsonProperty("err")] public int Error { get; set; }
        [JsonProperty("errmsg")] public string Message { get; set; }
        [JsonProperty("data")] public CatalogueResponse Data { get; set; }
    }

    internal const string UnlockedLabel = "NLCKD";
    internal static readonly HashSet<string> Unlocked = new HashSet<string>();
    internal static Dictionary<string, WeaponBuildPart[]> WeaponBuilds { get; private set; } = new();
    internal static InventoryController Inventory { get; private set; }
    internal static event Action Updated;
    private static IEftSession _session;
    private static InventoryController _menuInventory;
    private static bool _readQueued;
    private static bool _flushMail;
    private static Task _debugChange;
    internal static IEftSession DebugSession =>
        Ready && _session?.Profile != null && (_debugChange == null || _debugChange.IsCompleted) &&
        Singleton<ClientApplication<IEftSession>>.Instantiated &&
        ReferenceEquals(_session, Singleton<ClientApplication<IEftSession>>.Instance.GetClientBackEndSession()) ? _session : null;
    private static int _revision = -1;
    private static SpawnSession _requests;
    private static DiscardReceipt _pendingDiscard;
    private static Task _loading;
    internal static Task CurrentRead => _loading ?? Task.CompletedTask;
    internal static bool Ready => _revision >= 0 && OutOfRaid;
    internal static bool OutOfRaid => !(Singleton<AbstractGame>.Instantiated && Singleton<AbstractGame>.Instance.InRaid);
    internal static bool ReadyFor(InventoryController inventory) => Ready && ReferenceEquals(Inventory, inventory);
    internal static bool IsUnlocked(Item item) => item != null && Unlocked.Contains(item.StringTemplateId);

    internal static bool IsOfferUnlocked(Item item) => Ready && IsUnlocked(item) && LockedAttachments(item, firstOnly: true) == 0;

    // The menu snapshot also belongs to this PMC during Scav raids. An empty snapshot is valid.
    internal static bool NeedsUnlock(Item item) =>
        _revision >= 0 && item != null && CountLocked(item, firstOnly: true) != 0;

    private static int CountLocked(Item item, bool firstOnly)
    {
        int root = MissingFromCatalogue(item) ? 1 : 0;
        return firstOnly && root != 0 ? root : root + LockedAttachments(item, firstOnly);
    }

    internal static int LockedAttachments(Item item, bool firstOnly = false)
    {
        if (!(item is CompoundItem compound) || compound.Slots == null) return 0;
        int count = 0;
        foreach (var slot in compound.Slots)
        {
            var part = slot.ContainedItem;
            if (part == null) continue;
            count += CountLocked(part, firstOnly);
            if (firstOnly && count != 0) return count;
        }
        return count;
    }

    private static bool MissingFromCatalogue(Item item) => !IsUnlocked(item) && GearSales.CoversTemplate(item.Template);

    internal static bool AcquisitionMayUnlock(Item item)
    {
        if (item == null) return false;
        if (MissingFromCatalogue(item)) return true;
        // Discovery credits the contents of a delivered bag too, even though its tile ignores them.
        if (item is ContainerCollection collection)
            foreach (var child in collection.GetAllItemsFromCollection())
                if (MissingFromCatalogue(child)) return true;
        return false;
    }

    internal static void Enter(InventoryController inventory, bool bindMenuInventory = false)
    {
        if (!OutOfRaid || !Singleton<ClientApplication<IEftSession>>.Instantiated)
        {
            if (bindMenuInventory) WatchMenuInventory(null);
            return;
        }
        var session = Singleton<ClientApplication<IEftSession>>.Instance.GetClientBackEndSession();
        if (!ReferenceEquals(session, _session))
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
        if (bindMenuInventory && session != null && !ReferenceEquals(_menuInventory, inventory))
            WatchMenuInventory(inventory);
        // A read already in flight may predate this screen opening or belong to a retired controller.
        if (inventory != null && session != null && !CurrentRead.IsCompleted) QueueRefresh(flushMail: false);
        else Refresh();
    }

    private static void WatchMenuInventory(InventoryController inventory)
    {
        if (_menuInventory != null)
        {
            _menuInventory.AddItemEvent -= ItemAdded;
            EftScreenManager.Instance.OnScreenChanged -= ScreenChanged;
            Updated -= RefreshEditBuild;
        }
        _menuInventory = inventory;
        _readQueued = _flushMail = false;
        if (inventory != null)
        {
            inventory.AddItemEvent += ItemAdded;
            EftScreenManager.Instance.OnScreenChanged += ScreenChanged;
            Updated += RefreshEditBuild;
        }
    }

    private static bool InMailTransfer =>
        EftScreenManager.Instance.CurrentScreenController is TransferItemsScreen.TransferItemsScreenController transfer &&
        ReferenceEquals(transfer.InventoryController, _menuInventory);

    private static void ScreenChanged(EEftScreenType screen)
    {
        if (!OutOfRaid) return;
        var screens = EftScreenManager.Instance;
        // Forward navigation announces the controller before InitScreen assigns its Screen.
        // The registered view is already available, including when returning with Back.
        switch (screens.CurrentScreenController)
        {
            case WeaponModdingScreen.WeaponModdingScreenController live
                when screens.TryGetScreen(screen, out var liveView) && liveView is WeaponModdingScreen modding:
                ModdingDropdown.Bind(modding._menu);
                Enter(live.InventoryController);
                break;
            case EditBuildScreen.EditBuildScreenController editor
                when screens.TryGetScreen(screen, out var editorView) && editorView is EditBuildScreen build:
                ModdingDropdown.Bind(build._menu);
                Enter(editor.InventoryController);
                break;
            case TransferItemsScreen.TransferItemsScreenController transfer
                when ReferenceEquals(transfer.InventoryController, _menuInventory):
                Enter(_menuInventory);
                break;
        }
    }

    private static void RefreshEditBuild()
    {
        if (EftScreenManager.Instance.CurrentScreenController is EditBuildScreen.EditBuildScreenController { Closed: false } editor &&
            ReadyFor(editor.InventoryController) && editor.Screen != null && editor.Screen.isActiveAndEnabled)
            editor.Screen.CheckForVitalParts();
        TraderModding.RefreshEditor();
    }

    private static void ItemAdded(AddItemEventArgs change)
    {
        if (change.Status != CommandStatus.Succeed || !OutOfRaid || !AcquisitionMayUnlock(change.Item)) return;
        // Mail moves are predicted locally. Flea and trader deliveries arrive in confirmed profile changes.
        QueueRefresh(InMailTransfer);
    }

    private static void QueueRefresh(bool flushMail)
    {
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
        if (session == null || !ReferenceEquals(session, DebugSession)) return;
        _loading = _debugChange = ChangeCatalogueAsync(session, reset, CurrentRead);
    }

    private static async Task ChangeCatalogueAsync(IEftSession session, bool reset, Task previous)
    {
        try
        {
            await previous;
            if (!OutOfRaid || !ReferenceEquals(session, _session)) return;
            // A reset can revoke a visible choice even if its acknowledgement or refresh is lost.
            if (reset) _revision = -1;
            var done = new TaskCompletionSource<IResult>();
            session.SendOperationRightNow(new { Action = reset ? GearProtocol.ResetCatalogue : GearProtocol.UnlockAll }, done.SetResult);
            var result = await done.Task;
            if (!result.Succeed) throw new InvalidOperationException(result.Error);
            await ReadAndApply(session);
            if (ReferenceEquals(session, _session))
                NotificationManager.DisplayMessageNotification($"Catalogue updated. {Unlocked.Count} gear models available.");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning(ex);
            if (ReferenceEquals(session, _session)) Warn("Could not confirm the catalogue update. Reopen the stash to refresh.");
        }
    }

    private static async Task ReadAfterPending(IEftSession session, InventoryController inventory, Task previous)
    {
        await previous;
        // A mail add can join while the previous read is pending. Let its move reach EFT's queue before flushing.
        await Task.Yield();
        if (!ReferenceEquals(session, _session) || !ReferenceEquals(inventory, _menuInventory)) return;
        var flush = _flushMail;
        _readQueued = _flushMail = false;
        if (OutOfRaid) await RefreshAsync(session, flush ? inventory : null);
    }

    internal static async Task<bool> EnsureCatalogue(InventoryController inventory)
    {
        if (!OutOfRaid) return false;
        if (!ReadyFor(inventory) && (!ReferenceEquals(Inventory, inventory) || CurrentRead.IsCompleted)) Enter(inventory);
        await CurrentRead;
        return ReadyFor(inventory);
    }

    // A known revision omits the template lists. Receipts and quest progress are still current.
    private static async Task RefreshAsync(IEftSession session, InventoryController mailInventory = null)
    {
        try
        {
            if (mailInventory != null)
            {
                var result = await session.FlushOperationQueue();
                if (result.Failed || !ReferenceEquals(session, _session) || !ReferenceEquals(mailInventory, _menuInventory) || !OutOfRaid)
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
        if (!ReferenceEquals(session, _session)) return;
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
            : await RequestHandler.PostJsonAsync(path, JsonConvert.SerializeObject(new { knownRevision }));
        var reply = JsonConvert.DeserializeObject<Envelope>(json);
        if (reply?.Data == null || reply.Error != 0)
            throw new InvalidOperationException(reply?.Message ?? "The gear catalogue server did not respond.");
        return reply.Data;
    }

    internal static void Warn(string message) => NotificationManager.DisplayWarningNotification(message);

    internal static async void Run(Task operation)
    {
        try { await operation; }
        catch (Exception ex)
        {
            Plugin.Log.LogError(ex);
            Warn("Gear action could not finish. Any issued items are in your stash.");
        }
    }

    internal static async Task<List<Item>> Spawn(IReadOnlyList<SpawnLine> lines)
    {
        if (!Ready) return null;
        var session = _session;
        var inventory = Inventory;
        try
        {
            await CurrentRead;
            if (!ReferenceEquals(session, _session) || !Ready) return null;
            async Task<string> Send(long sequence, IReadOnlyList<SpawnLine> request)
            {
                // Receipt recovery can span a session change, raid start, or catalogue reset.
                if (!ReferenceEquals(session, _session) || !Ready)
                    throw new SpawnNotice("Reopen your stash to request gear.");
                var done = new TaskCompletionSource<IResult>();
                var action = request.Count == 1 && request[0].BuildParts != null ? GearProtocol.Assemble : GearProtocol.Action;
                session.SendOperationRightNow(new { Action = action, sequence, lines = request }, done.SetResult);
                return (await done.Task).Error;
            }
            var receipt = await _requests.Issue(lines, Unlocked, Send, async () => (await Fetch(GearProtocol.Receipt)).Receipt);
            if (!ReferenceEquals(session, _session)) return null;
            var found = new Dictionary<string, Item>();
            foreach (var item in inventory.Inventory.GetPlayerItems(EPlayerItems.Stash))
                found[item.Id] = item;
            var roots = new List<Item>(receipt.RootIds.Length);
            foreach (var id in receipt.RootIds)
            {
                if (!found.TryGetValue(id, out var item))
                {
                    Warn("Gear was issued to your stash. Reopen the profile to synchronize inventory.");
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
        bool Current() => ReferenceEquals(session, _session) && ReadyFor(inventory);
        async Task<DiscardReceipt> Read() => (await Fetch(GearProtocol.Receipt)).Discard ??
            throw new InvalidOperationException("The server did not return a stash cleanup receipt.");
        async Task<string> Send(DiscardReceipt request)
        {
            var done = new TaskCompletionSource<IResult>();
            session.SendOperationRightNow(new { Action = GearProtocol.Discard, sequence = request.Sequence,
                requestId = request.RequestId }, done.SetResult);
            return (await done.Task).Error;
        }

        var receipt = await Read();
        if (!Current() || !screenCurrent()) return;
        var pending = _pendingDiscard;
        string error = null;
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
        // A lost item-event response can leave the local stash one deletion delta behind.
        var deleted = new HashSet<string>(receipt.RootIds);
        bool NeedsSync()
        {
            if (deleted.Count != 0)
                foreach (var item in inventory.Inventory.GetPlayerItems(EPlayerItems.All))
                    if (deleted.Contains(item.Id)) return true;
            return false;
        }
        if (NeedsSync())
        {
            await Send(pending);
            if (!Current()) return;
            if (NeedsSync()) throw new InvalidOperationException("Reload the profile to synchronize the inventory.");
        }
        _pendingDiscard = null;
        NotificationManager.DisplayMessageNotification($"Discarded {receipt.RootIds.Length} items, skipped {receipt.Skipped}");
    }

    internal static Task<List<Item>> One(string template) =>
        Spawn(new[] { new SpawnLine { TemplateId = template, Quantity = 1 } });
}
