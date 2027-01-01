using System.Collections.Concurrent;
using HarmonyLib;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;

namespace Liquidwarp.Catalogue.Server;

[Injectable(InjectionType.Singleton)]
public sealed class GearService(ProfileHelper profiles, GearDefinitions gear, InventoryHelper inventory, SaveServer saves,
    HttpResponseUtil http, ServerSettings settings, ISptLogger<GearService> logger)
{
    private readonly ConcurrentDictionary<MongoId, SemaphoreSlim> _gates = new();
    private readonly ConcurrentDictionary<MongoId, byte> _pendingSaves = new();
    // Use SPT's per-profile save lock during publication so autosave cannot see half a grant.
    private static readonly AccessTools.FieldRef<SaveServer, ConcurrentDictionary<MongoId, SemaphoreSlim>> SaveLocks =
        AccessTools.FieldRefAccess<SaveServer, ConcurrentDictionary<MongoId, SemaphoreSlim>>("saveLocks");
    private static readonly AccessTools.FieldRef<SaveServer, ConcurrentDictionary<MongoId, string>> SaveHashes =
        AccessTools.FieldRefAccess<SaveServer, ConcurrentDictionary<MongoId, string>>("saveMd5");

    public SemaphoreSlim Gate(MongoId id) => _gates.GetOrAdd(id, _ => new(1, 1));
    private SemaphoreSlim SaveLock(MongoId id) => SaveLocks(saves).GetOrAdd(id, _ => new(1, 1));

    internal bool RestorationEnabled => settings.RestoreUnlockedItems;

    // Called inside the same serialized inventory batch as spawn and ordinary ownership discovery.
    internal async ValueTask<ItemEventRouterResponse> ChangeCatalogue(MongoId id, PmcData pmc, bool reset,
        ItemEventRouterResponse output)
    {
        if (saves.IsProfileInvalidOrUnloadable(id) || pmc.Inventory?.Items == null)
            return http.AppendErrorToOutput(output, "The PMC catalogue is unavailable.");
        var profile = profiles.GetFullProfile(id);
        var previous = ReadLedger(id, profile);
        var next = reset
            ? new UnlockLedger().Discover(Discovery.Owned(pmc.Inventory, gear), gear)
            : previous.Discover(gear.AllTemplates, gear);
        if (!previous.Templates.SetEquals(next.Templates))
        {
            StoreLedger(id, profile, previous, previous.WithTemplates(next.Templates));
            _pendingSaves[id] = 1;
        }
        await SaveGrant(id);
        return output;
    }

    private UnlockLedger ReadLedger(MongoId id, SptProfile profile)
    {
        var ledger = UnlockLedger.Read(profile, out var restored);
        if (restored)
        {
            // A receipt read can be the first access to an old profile after a server restart.
            var updated = ledger.ReconcileWeapons(gear);
            StoreLedger(id, profile, ledger, updated, restored: true);
            return updated;
        }
        return ledger;
    }

    private void StoreLedger(MongoId id, SptProfile profile, UnlockLedger previous, UnlockLedger current,
        bool restored = false)
    {
        var changed = !ReferenceEquals(previous, current);
        if (!changed && !restored) return;
        var gate = SaveLock(id);
        gate.Wait();
        try
        {
            // Include inherited boxes on restore so profiles earned before this update catch up.
            foreach (var tpl in gear.UnlockedTemplates(current.Templates))
            {
                if (previous.Templates.Contains(tpl) || gear.ExaminedByDefault(tpl)) continue;
                // SPT shares examinations between characters. False is an unread handbook entry.
                profile.CharacterData?.PmcData?.Encyclopedia?.TryAdd(tpl, false);
                profile.CharacterData?.ScavData?.Encyclopedia?.TryAdd(tpl, false);
            }
            current.Write(profile);
        }
        finally { gate.Release(); }
    }

    // Observe every acquisition, even if a later command in the batch removes it.
    public void Observe(MongoId id)
    {
        try
        {
            var profile = profiles.GetFullProfile(id);
            if (profile?.CharacterData?.PmcData?.Inventory?.Items != null)
                DiscoverOwned(id, profile, ReadLedger(id, profile));
        }
        catch (Exception ex) { logger.Error($"Gear discovery failed: {ex}"); }
    }

    // Login and final PMC results discover ownership before changing condition.
    internal void RestoreProfile(MongoId id, SptProfile? profile = null)
    {
        if (!RestorationEnabled) return;
        try
        {
            if (profile == null && !saves.ProfileExists(id)) return;
            profile ??= profiles.GetFullProfile(id);
            if (PmcInventory(profile) is not { } inventory) return;
            var ledger = DiscoverOwned(id, profile, ReadLedger(id, profile));
            RestoreItems(id, inventory, ledger.Templates, null);
        }
        catch (Exception ex) { logger.Error($"Profile restoration failed: {ex}"); }
    }

    // Each command already ran discovery. Only correct items that survived the entire batch.
    internal void RestoreBatch(MongoId id, ItemChanges changes, HashSet<MongoId>? affected)
    {
        if (!RestorationEnabled) return;
        try
        {
            foreach (var item in changes.NewItems!) (affected ??= []).Add(item.Id);
            foreach (var item in changes.ChangedItems!) (affected ??= []).Add(item.Id);
            if (affected == null) return;
            foreach (var item in changes.DeletedItems) affected.Remove(item.Id);
            if (affected.Count == 0) return;
            var profile = profiles.GetFullProfile(id);
            if (PmcInventory(profile) is not { } inventory) return;
            var restored = RestoreItems(id, inventory, UnlockLedger.Read(profile).Templates, affected);
            if (restored != null) MergeRestoredItems(changes, restored);
        }
        catch (Exception ex) { logger.Error($"Inventory restoration failed: {ex}"); }
    }

    private static BotBaseInventory? PmcInventory(SptProfile profile)
    {
        if (profile.ProfileInfo is { IsWiped: true } or { InvalidOrUnloadableProfile: true }) return null;
        var inventory = profile.CharacterData?.PmcData?.Inventory;
        return inventory?.Items == null ? null : inventory;
    }

    private Dictionary<MongoId, Item>? RestoreItems(MongoId id, BotBaseInventory inventory, HashSet<string> earned,
        HashSet<MongoId>? affected)
    {
        if (!gear.MayRestore(inventory.Items!, earned, affected)) return null;

        var saveLock = SaveLock(id);
        saveLock.Wait();
        try { return gear.RestoreUnlocked(inventory, earned, affected); }
        finally { saveLock.Release(); }
    }

    private static void MergeRestoredItems(ItemChanges changes, Dictionary<MongoId, Item> restored)
    {
        // Replace stale copies and send each correction once. EFT already knows about
        // predicted moves and partial uses, so those need a change entry, not a new item.
        var added = changes.NewItems!;
        var changed = changes.ChangedItems!;
        changed.RemoveAll(item => restored.ContainsKey(item.Id));
        for (var i = 0; i < added.Count; i++)
            if (restored.Remove(added[i].Id, out var item)) added[i] = item;
        changed.AddRange(restored.Values);
    }

    private UnlockLedger DiscoverOwned(MongoId id, SptProfile profile, UnlockLedger previous)
    {
        var inventory = profile.CharacterData?.PmcData?.Inventory;
        if (inventory?.Items == null || !Discovery.MayUnlock(inventory, gear, previous.Templates)) return previous;
        var updated = previous.Discover(Discovery.Owned(inventory, gear), gear);
        StoreLedger(id, profile, previous, updated);
        return updated;
    }

    public ValueTask<CatalogueResponse> ReadReceipts(MongoId id, CancellationToken ct) =>
        Read(id, receiptsOnly: true, knownRevision: null, ct);

    public ValueTask<CatalogueResponse> ReadCatalogue(MongoId id, int? knownRevision, CancellationToken ct) =>
        Read(id, receiptsOnly: false, knownRevision, ct);

    private async ValueTask<CatalogueResponse> Read(MongoId id, bool receiptsOnly, int? knownRevision, CancellationToken ct)
    {
        var gate = Gate(id);
        await gate.WaitAsync(ct);
        try
        {
            if (_pendingSaves.ContainsKey(id)) await SaveGrant(id);
            var profile = profiles.GetFullProfile(id);
            var state = ReadLedger(id, profile);
            if (receiptsOnly)
                return new CatalogueResponse { Revision = state.Revision, Receipt = state.Receipt, Discard = state.Discard };

            // Catalogue reads also discover direct stash grants made outside the inventory queue.
            state = DiscoverOwned(id, profile, state);
            if (!knownRevision.HasValue)
            {
                var updated = state.ReconcileWeapons(gear);
                StoreLedger(id, profile, state, updated);
                state = updated;
            }
            var catalogue = new CatalogueResponse
            {
                Revision = state.Revision, Receipt = state.Receipt, Categories = settings.Categories,
                UnlockThresholds = settings.UnlockThresholds
            };
            if (knownRevision == catalogue.Revision) return catalogue;
            var unlocked = gear.UnlockedTemplates(state.Templates).ToHashSet();
            if (profile.CharacterData?.PmcData?.Encyclopedia is { } encyclopedia)
                catalogue.Examined = encyclopedia.Keys.Select(t => t.ToString()).Where(unlocked.Contains).ToArray();
            catalogue.Templates = unlocked.Where(t => gear.CanIssue(t))
                .Order(StringComparer.Ordinal).ToArray();
            foreach (var tpl in catalogue.Templates)
                if (gear.IsWeapon(tpl))
                    catalogue.WeaponBuilds.Add(tpl, gear.Recipe(tpl).Select(p => new WeaponBuildPart
                    {
                        TemplateId = p.Template.ToString(), ParentIndex = p.ParentIndex, SlotId = p.Slot
                    }).ToArray());
            return catalogue;
        }
        finally { gate.Release(); }
    }

    // Invoked inside EFT's serialized item-event batch. The server resolves the profile and any source magazine.
    public async ValueTask<ItemEventRouterResponse> Spawn(MongoId id, PmcData pmc, SpawnRequest request,
        ItemEventRouterResponse output, CancellationToken ct)
    {
        try
        {
            if (saves.IsProfileInvalidOrUnloadable(id)) throw new SpawnRejected("Unable to save this profile.");
            var profile = profiles.GetFullProfile(id);
            var ledger = ReadLedger(id, profile);
            var batch = SpawnBatch.Stage(request.Sequence, request.Lines, ledger, gear, inventory, pmc, id,
                settings.SpawnedGearFoundInRaid);
            if (batch.Additions.Count > 0)
            {
                var saveLock = SaveLock(id);
                await saveLock.WaitAsync(ct);
                try
                {
                    pmc.Inventory!.Items!.AddRange(batch.Additions);
                    (ledger with { Receipt = batch.Receipt }).Write(profile);
                    _pendingSaves[id] = 1;
                }
                finally { saveLock.Release(); }
            }
            // Once issued, finish saving even if the caller disconnected.
            await SaveGrant(id);
            output.ProfileChanges[id].Items!.NewItems!.AddRange(batch.Additions);
            return output;
        }
        catch (SpawnRejected error) { return http.AppendErrorToOutput(output, error.Message, error.Code); }
    }

    internal async ValueTask<ItemEventRouterResponse> Discard(MongoId id, PmcData pmc, DiscardRequest request,
        ItemEventRouterResponse output, CancellationToken ct)
    {
        if (saves.IsProfileInvalidOrUnloadable(id) || pmc.Inventory?.Items == null || pmc.Inventory.Stash == null)
            return http.AppendErrorToOutput(output, "The PMC stash is unavailable.");
        var profile = profiles.GetFullProfile(id);
        var ledger = ReadLedger(id, profile);
        var receipt = ledger.Discard;
        if (request.Sequence < 1 || !Guid.TryParseExact(request.RequestId, "N", out _) ||
            !(request.Sequence == receipt.Sequence && request.RequestId == receipt.RequestId ||
              request.Sequence - 1 == receipt.Sequence))
            return http.AppendErrorToOutput(output, "Stash cleanup requests are out of sync.");

        if (request.Sequence != receipt.Sequence)
        {
            PmcData staged;
            try { (staged, receipt) = StashCleanup.Stage(pmc, ledger, gear, inventory, id, request); }
            catch (SpawnRejected ex) { return http.AppendErrorToOutput(output, ex.Message); }
            var gate = SaveLock(id);
            await gate.WaitAsync(ct);
            try
            {
                pmc.Inventory.Items = staged.Inventory!.Items;
                pmc.InsuredItems = staged.InsuredItems;
                (ledger with { Discard = receipt }).Write(profile);
                _pendingSaves[id] = 1;
            }
            finally { gate.Release(); }
        }
        await SaveGrant(id);
        // EFT removes the old trees before adding the loose stacks. Replay only surviving stash
        // items from the saved receipt, never unload or grant the rounds a second time.
        var delta = output.ProfileChanges[id].Items!;
        foreach (var root in receipt.RootIds)
            delta.DeletedItems!.Add(new DeletedItem { Id = root });
        if (receipt.AmmoIds.Length > 0)
        {
            var ammo = receipt.AmmoIds.ToHashSet();
            var stash = pmc.Inventory.Stash.Value.ToString();
            delta.NewItems!.AddRange(pmc.Inventory.Items!.Where(i => i.ParentId == stash && ammo.Contains(i.Id.ToString())));
        }
        return output;
    }

    private async Task SaveGrant(MongoId id)
    {
        try
        {
            await saves.SaveProfileAsync(id);
            _pendingSaves.TryRemove(id, out _);
        }
        catch
        {
            // SPT caches the hash before its disk write. A read or retry must try that same snapshot again.
            SaveHashes(saves).TryRemove(id, out _);
            throw;
        }
    }
}
