using HarmonyLib;
using System.Runtime.CompilerServices;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.DI.Routing;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Request;
using SPTarkov.Server.Core.Models.Eft.Health;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Services.InRaid;

namespace Liquidwarp.Catalogue.Server;

[Injectable(TypePriority = OnLoadOrder.Preload + 1)]
public sealed class Mod(GearService service) : IOnLoad
{
    internal static GearService Gear { get; private set; } = null!;

    public Task OnLoadAsync(CancellationToken ct = default)
    {
        Gear = service;
        new Harmony(MyModInfo.MOD_GUID).PatchAll(typeof(Mod).Assembly);
        return Task.CompletedTask;
    }
}

[HarmonyPatch(typeof(GameController), nameof(GameController.GameStart))]
internal static class GameStartPatch
{
    private static void Postfix(MongoId sessionId, ref Task __result)
    {
        if (Mod.Gear.RestorationEnabled) __result = Finish(__result, sessionId);
    }

    private static async Task Finish(Task login, MongoId id)
    {
        await login;
        var gate = Mod.Gear.Gate(id);
        await gate.WaitAsync();
        try { Mod.Gear.RestoreProfile(id); }
        finally { gate.Release(); }
    }
}

// SPT has applied insurance and death losses. The caller saves the profile after this returns.
[HarmonyPatch(typeof(LocationLifecycleService), "HandlePostRaidPmc")]
internal static class PostRaidPmcPatch
{
    private static void Postfix(MongoId sessionId, SptProfile fullServerProfile, bool isTransfer)
    {
        if (isTransfer || !Mod.Gear.RestorationEnabled) return;
        var gate = Mod.Gear.Gate(sessionId);
        gate.Wait();
        try { Mod.Gear.RestoreProfile(sessionId, fullServerProfile); }
        finally { gate.Release(); }
    }
}

[HarmonyPatch(typeof(ProfileCallbacks), nameof(ProfileCallbacks.GetProfileData))]
internal static class ProfilePatch
{
    private static void Prefix(MongoId sessionID, out SemaphoreSlim __state)
    {
        var gate = Mod.Gear.Gate(sessionID);
        gate.Wait();
        __state = gate;
        Mod.Gear.Observe(sessionID);
    }

    // GetProfileData clones the live profile synchronously before returning the streamed body.
    private static void Finalizer(SemaphoreSlim? __state) => __state?.Release();
}

[HarmonyPatch(typeof(ItemEventCallbacks), nameof(ItemEventCallbacks.HandleEvents))]
internal static class InventoryBatchPatch
{
    private static void Prefix(MongoId sessionID, out SemaphoreSlim __state)
    {
        __state = Mod.Gear.Gate(sessionID);
        __state.Wait();
    }

    private static void Postfix(ref ValueTask<string> __result, SemaphoreSlim __state) =>
        __result = Finish(__result, __state);

    private static async ValueTask<string> Finish(ValueTask<string> pending, SemaphoreSlim gate)
    {
        try { return await pending; }
        finally { gate.Release(); }
    }
}

// Still under InventoryBatchPatch's gate, immediately before SPT clones the response.
[HarmonyPatch(typeof(EventOutputHolder), nameof(EventOutputHolder.UpdateOutputProperties))]
internal static class InventoryOutputPatch
{
    private static void Postfix(EventOutputHolder __instance, MongoId sessionId)
    {
        if (!Mod.Gear.RestorationEnabled) return;
        var output = __instance.GetOutput(sessionId);
        if (output.ProfileChanges.TryGetValue(sessionId, out var profile) && profile.Items is { } changes)
            Mod.Gear.RestoreBatch(sessionId, changes, InventoryBatch.For(output).Affected);
    }
}

// SPT shares one output across a request, then replaces it.
internal sealed class InventoryBatch
{
    private static readonly ConditionalWeakTable<ItemEventRouterResponse, InventoryBatch> Batches = new();
    internal static InventoryBatch For(ItemEventRouterResponse output) => Batches.GetOrCreateValue(output);

    internal int Next;
    internal HashSet<MongoId>? Affected;

    internal void Record(MongoId id) => (Affected ??= []).Add(id);

    internal void RecordTransferredItems(PmcData pmc, MongoId root)
    {
        // Snapshot the moved tree before a later command can add or remove contents.
        if (pmc.Inventory?.Items is not { } items) return;
        foreach (var item in items.GetItemWithChildren(root)) Record(item.Id);
    }
}

[HarmonyPatch(typeof(ItemEventRouter), nameof(ItemEventRouter.HandleItemEvent))]
internal static class InventoryActionPatch
{
    private readonly record struct Command(InventoryBatch Batch, int Index, MongoId? PredictedItem);

    // EFT predicts these actions, so SPT may omit their items from the response.
    // A transfer must bring a new ID into the PMC inventory. Ignore ordinary stash moves.
    private static MongoId? PredictedItem(BaseInteractionRequestData body, PmcData pmc) => body switch
    {
        OffraidHealRequestData heal => heal.Item,
        OffraidEatRequestData eat => eat.Item,
        InventoryMoveRequestData { FromOwner: not null, Item: { } root }
            when pmc.Inventory?.Items is { } items && !items.Exists(item => item.Id == root) => root,
        _ => (MongoId?)null // Avoid MongoId's implicit conversion from a null string.
    };

    // EFT associates warnings with the command's index, including queued moves before a spawn.
    private static void Prefix(MongoId sessionID, ItemEventRouterResponse output, PmcData pmcData,
        BaseInteractionRequestData body, out Command __state)
    {
        var batch = InventoryBatch.For(output);
        __state = new(batch, batch.Next++, Mod.Gear.RestorationEnabled ? PredictedItem(body, pmcData) : null);
        Mod.Gear.Observe(sessionID);
    }

    private static void Postfix(string url, MongoId sessionID, PmcData pmcData, BaseInteractionRequestData body,
        Command __state, ref ValueTask<ItemEventRouterResponse> __result) =>
        __result = After(__result, sessionID, url, pmcData, body, __state);

    private static async ValueTask<ItemEventRouterResponse> After(ValueTask<ItemEventRouterResponse> pending,
        MongoId id, string action, PmcData pmc, BaseInteractionRequestData body, Command command)
    {
        var result = await pending;
        if (result.Warnings is not { Count: > 0 })
        {
            Mod.Gear.Observe(id);
            if (command.PredictedItem is { } item)
            {
                if (body is InventoryMoveRequestData) command.Batch.RecordTransferredItems(pmc, item);
                else command.Batch.Record(item);
            }
        }
        else if (action is GearProtocol.Action or GearProtocol.Discard or GearProtocol.UnlockAll or GearProtocol.ResetCatalogue)
            result.Warnings[^1].Index = command.Index;
        return result;
    }
}
