using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using Newtonsoft.Json;
using SPT.Common.Http;

namespace Liquidwarp.BottomlessRack.Client;

internal static class GearClient
{
    private sealed class Envelope
    {
        [JsonProperty("err")] public int Error { get; set; }
        [JsonProperty("errmsg")] public string Message { get; set; }
        [JsonProperty("data")] public Catalogue Data { get; set; }
    }

    internal static readonly HashSet<string> Unlocked = new HashSet<string>();
    internal static Dictionary<string, WeaponBuildPart[]> WeaponBuilds { get; private set; } = new();
    internal static InventoryController Inventory { get; private set; }
    internal static event Action Updated;
    private static IEftSession _session;
    private static Task _debugChange;
    internal static IEftSession DebugSession =>
        Ready && _session?.Profile != null && (_debugChange == null || _debugChange.IsCompleted) &&
        Singleton<ClientApplication<IEftSession>>.Instantiated &&
        ReferenceEquals(_session, Singleton<ClientApplication<IEftSession>>.Instance.GetClientBackEndSession()) ? _session : null;
    private static int _revision = -1;
    private static SpawnSession _requests;
    private static Task _loading;
    internal static Task CurrentRead => _loading ?? Task.CompletedTask;
    internal static bool Ready => _revision >= 0 && OutOfRaid;
    internal static bool OutOfRaid => !(Singleton<AbstractGame>.Instantiated && Singleton<AbstractGame>.Instance.InRaid);
    internal static bool ReadyFor(InventoryController inventory) => Ready && ReferenceEquals(Inventory, inventory);
    internal static bool IsUnlocked(Item item) => item != null && Unlocked.Contains(item.StringTemplateId);

    internal static void Enter(InventoryController inventory)
    {
        if (!OutOfRaid || !Singleton<ClientApplication<IEftSession>>.Instantiated) return;
        var session = Singleton<ClientApplication<IEftSession>>.Instance.GetClientBackEndSession();
        if (!ReferenceEquals(session, _session))
        {
            _session = session;
            _revision = -1;
            _requests = new SpawnSession();
            Unlocked.Clear();
            WeaponBuilds.Clear();
            PreviewRows.Reset();
            _loading = null;
        }
        Inventory = inventory;
        Refresh();
    }

    internal static void Refresh()
    {
        if (_session == null || !OutOfRaid || !CurrentRead.IsCompleted) return;
        _loading = RefreshAsync(_session);
    }

    // A poll already in flight may have read the profile before the purchase was delivered.
    internal static Task RefreshAfterPurchase() => _loading = ReadAfterPurchase(_session, CurrentRead);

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

    private static async Task ReadAfterPurchase(IEftSession session, Task previous)
    {
        await previous;
        if (session != null && ReferenceEquals(session, _session) && OutOfRaid)
            await RefreshAsync(session);
    }

    internal static async Task<bool> EnsureCatalogue(InventoryController inventory)
    {
        if (!OutOfRaid) return false;
        if (!ReadyFor(inventory)) Enter(inventory);
        await CurrentRead;
        return ReadyFor(inventory);
    }

    // A known revision omits the template lists. Receipts and quest progress are still current.
    private static async Task RefreshAsync(IEftSession session)
    {
        try { await ReadAndApply(session); }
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
        var pmc = session.Profile;
        // Accepting Circulate can create a counter while the catalogue revision stays the same.
        if (data.CirculateProgress is int count && pmc?.TaskConditionCounters != null &&
            pmc.TaskConditionCounters.TryGetValue(CirculateObjective.ConditionId, out var counter))
            counter.Value = count;
        if (_revision == data.Revision) return;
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

    private static async Task<Catalogue> Fetch(string path, int knownRevision = -1)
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
            if (!ReferenceEquals(session, _session) || !OutOfRaid) return null;
            async Task<string> Send(long sequence, IReadOnlyList<SpawnLine> request)
            {
                // Recovering a previous receipt can take us past the earlier raid check.
                if (!ReferenceEquals(session, _session) || !OutOfRaid)
                    throw new SpawnNotice("Reopen your stash to request gear.");
                var done = new TaskCompletionSource<IResult>();
                session.SendOperationRightNow(new { Action = GearProtocol.Action, sequence, lines = request }, done.SetResult);
                return (await done.Task).Error;
            }
            var receipt = await _requests.Issue(lines, Send, async () => (await Fetch(GearProtocol.Receipt)).Receipt);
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

    internal static Task<List<Item>> One(string template) =>
        Spawn(new[] { new SpawnLine { TemplateId = template, Quantity = 1 } });
}
