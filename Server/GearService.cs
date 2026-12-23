using System.Collections.Concurrent;
using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;

namespace Liquidwarp.Catalogue.Server;

[Injectable(InjectionType.Singleton)]
public sealed class GearService(ProfileHelper profiles, GearDefinitions gear, InventoryHelper inventory, SaveServer saves,
    HttpResponseUtil http, ServerSettings settings)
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

    // Called inside the same serialized inventory batch as spawn and ordinary ownership discovery.
    internal async ValueTask<ItemEventRouterResponse> ChangeCatalogue(MongoId id, PmcData pmc, bool reset,
        ItemEventRouterResponse output)
    {
        if (saves.IsProfileInvalidOrUnloadable(id) || pmc.Inventory?.Items == null)
            return http.AppendErrorToOutput(output, "The PMC catalogue is unavailable.");
        var profile = profiles.GetFullProfile(id);
        var previous = ReadLedger(id, profile);
        var next = reset
            ? new UnlockLedger().Discover(Discovery.Owned(pmc.Inventory), gear)
            : previous.Discover(gear.AllTemplates, gear);
        var hasStoredUnlocks = profile.DisabledModdedContent?.ContainsKey(MyModInfo.MOD_GUID) == true;
        if ((reset && hasStoredUnlocks) || !previous.Templates.SetEquals(next.Templates))
        {
            var gate = SaveLock(id);
            await gate.WaitAsync();
            try
            {
                ApplyLedger(profile, previous, previous.WithTemplates(next.Templates));
                if (reset) profile.DisabledModdedContent?.Remove(MyModInfo.MOD_GUID);
                _pendingSaves[id] = 1;
            }
            finally { gate.Release(); }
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
        if (!restored && ReferenceEquals(previous, current)) return;
        var gate = SaveLock(id);
        gate.Wait();
        try { ApplyLedger(profile, previous, current); }
        finally { gate.Release(); }
    }

    // Caller holds the profile save lock.
    private void ApplyLedger(SptProfile profile, UnlockLedger previous, UnlockLedger current)
    {
        if (!ReferenceEquals(previous, current))
            foreach (var tpl in current.Templates)
            {
                if (previous.Templates.Contains(tpl) || gear.ExaminedByDefault(tpl)) continue;
                // SPT shares examinations between characters. False is an unread handbook entry.
                profile.CharacterData?.PmcData?.Encyclopedia?.TryAdd(tpl, false);
                profile.CharacterData?.ScavData?.Encyclopedia?.TryAdd(tpl, false);
            }
        current.Write(profile);
    }

    public void Observe(MongoId id)
    {
        var profile = profiles.GetFullProfile(id);
        if (profile?.CharacterData?.PmcData?.Inventory?.Items != null)
            DiscoverOwned(id, profile, ReadLedger(id, profile));
    }

    private UnlockLedger DiscoverOwned(MongoId id, SptProfile profile, UnlockLedger previous)
    {
        var inventory = profile.CharacterData?.PmcData?.Inventory;
        if (inventory?.Items == null) return previous;
        // Direct grants can arrive between commands. Check every time, but build the parent
        // index only when an eligible template could actually change the ledger.
        foreach (var item in inventory.Items)
        {
            if (gear.EligibleTemplateId(item.Template) is not { } tpl || previous.Templates.Contains(tpl)) continue;
            var updated = previous.Discover(Discovery.Owned(inventory), gear);
            StoreLedger(id, profile, previous, updated);
            return updated;
        }
        return previous;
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
            var catalogue = new CatalogueResponse { Revision = state.Revision, Receipt = state.Receipt };
            if (knownRevision == catalogue.Revision) return catalogue;
            if (profile.CharacterData?.PmcData?.Encyclopedia is { } encyclopedia)
                catalogue.Examined = encyclopedia.Keys.Select(t => t.ToString()).Where(state.Templates.Contains).ToArray();
            catalogue.Templates = state.Templates.Where(t => MongoId.IsValidMongoId(t) && gear.CanIssue(t))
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

    // Invoked inside EFT's serialized item-event batch. The client never supplies a profile or an item ID.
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
            try { receipt = StashCleanup.Plan(pmc.Inventory, ledger, gear, request.Sequence, request.RequestId!); }
            catch (SpawnRejected ex) { return http.AppendErrorToOutput(output, ex.Message); }
            // RemoveItem updates both lists. Work on copies until the full operation is ready to publish.
            var staged = pmc with { Inventory = pmc.Inventory with { Items = [.. pmc.Inventory.Items] },
                InsuredItems = [.. pmc.InsuredItems ?? []] };
            foreach (var root in receipt.RootIds) inventory.RemoveItem(staged, root, id);
            var gate = SaveLock(id);
            await gate.WaitAsync(ct);
            try
            {
                pmc.Inventory.Items = staged.Inventory.Items;
                pmc.InsuredItems = staged.InsuredItems;
                (ledger with { Discard = receipt }).Write(profile);
                _pendingSaves[id] = 1;
            }
            finally { gate.Release(); }
        }
        await SaveGrant(id);
        // EFT applies del entries only to IDs present locally. Replay can repair a lost delta.
        foreach (var root in receipt.RootIds)
            output.ProfileChanges[id].Items!.DeletedItems!.Add(new DeletedItem { Id = root });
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
