using System.Diagnostics;
using System.Text.Json;
using HarmonyLib;
using Liquidwarp.Catalogue.Server;
using NUnit.Framework;
using SPTarkov.Common.Extensions;
using SPTarkov.Server.Core.DI.Routing;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Request;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;

namespace Liquidwarp.Catalogue.Tests;

public sealed class IntegrationTests : ServerFixture
{
    [Test]
    public void InstalledServerSatisfiesModMetadata()
    {
        var version = SPTarkov.Server.Core.Utils.ProgramStatics.SPT_VERSION();
        Assert.That(new ModMetadata().SptVersion.IsSatisfied(version, includePrerelease: true), Is.True, version.ToString());
    }

    private async Task<CatalogueResponse> ReadCatalogue(int? knownRevision = null)
    {
        var body = knownRevision.HasValue ? JsonSerializer.Serialize(new { knownRevision }) : null;
        var router = new CatalogueRouter(Json, Http, Service);
        var response = await router.HandleStaticAsync(GearProtocol.Catalogue, body, Session, "");
        using var reply = JsonDocument.Parse((string)response);
        return reply.RootElement.GetProperty("data").Deserialize<CatalogueResponse>()!;
    }

    [Test]
    public async Task CatalogueExcludesAmbiguousAmmoBoxesButKeepsSupportedBoxesForTheSameRound()
    {
        var ambiguous = ItemTpl.AMMOBOX_545X39_BT_120RND;
        var supported = ItemTpl.AMMOBOX_545X39_BT_120RND_DAMAGED;
        var original = Templates.Items[ambiguous];
        var props = original.Properties!;
        var slot = props.StackSlots!.Single();
        var filters = slot.Properties!;
        var filter = filters.Filters!.Single() with { Filter = [ItemTpl.AMMO_545X39_BT, ItemTpl.AMMO_545X39_T] };
        try
        {
            Templates.Items[ambiguous] = original with { Properties = props with
                { StackSlots = [slot with { Properties = filters with { Filters = [filter] } }] } };
            await LoadGear();
            Award(Ammo);
            var catalogue = await ReadCatalogue();
            Assert.That(catalogue.Templates, Does.Contain(supported.ToString()).And.Not.Contain(ambiguous.ToString()));
            Assert.That((await Issue(1, (ambiguous, 1))).Warnings, Is.Not.Empty);
        }
        finally { Templates.Items[ambiguous] = original; }
    }

    [Test]
    public async Task OlderCleanupReceiptKeepsItsReplayData()
    {
        var requestId = Guid.NewGuid().ToString("N");
        var removed = new MongoId().ToString();
        var returned = new MongoId().ToString();
        Profile.SptData!.GetExtensionData()[MyModInfo.MOD_GUID] = JsonSerializer.SerializeToElement(new
        {
            schemaVersion = 1,
            lastDiscard = new { sequence = 7, requestId, rootIds = new[] { removed }, ammoIds = new[] { returned }, skipped = 3 }
        });

        var receipt = (await Service.ReadReceipts(Session, default)).Discard!;
        Assert.That(receipt.Sequence, Is.EqualTo(7));
        Assert.That(receipt.RequestId, Is.EqualTo(requestId));
        Assert.That(receipt.RootIds, Is.EqualTo(new[] { removed }));
        Assert.That(receipt.AmmoIds, Is.EqualTo(new[] { returned }));
        Assert.That(JsonSerializer.SerializeToElement(receipt).TryGetProperty("skipped", out _), Is.False);
    }

    [Test]
    public async Task HistoricalUnlockSurvivesAStockSaveWithoutCatalogue()
    {
        Profile.CharacterData!.ScavData = new() { Info = new() };
        var optic = NewStashItem(Optic, 0, 0);
        var ammo = NewStashItem(Ammo, 1, 0) with { Upd = new() { StackObjectsCount = 20 } };
        Items.AddRange([optic, ammo]);
        var earned = await ReadCatalogue();
        Assert.That(earned.Templates, Is.EqualTo(new[] { Optic }));
        var grant = await Issue(1, (Optic, 1));
        Assert.That(grant.Warnings, Is.Empty);
        var issuedId = grant.ProfileChanges[Session].Items!.NewItems!.Single().Id.ToString();
        var cleanupRequest = new DiscardReceipt { Sequence = 1, RequestId = Guid.NewGuid().ToString("N") };
        using var cleanup = JsonDocument.Parse(GearProtocol.DiscardCommand(cleanupRequest));
        Assert.That((await Send(Callbacks(new SpawnRouter(Service)), cleanup.RootElement)).Warnings, Is.Empty);
        Assert.That(Items.Any(i => i.Template == Optic), Is.False);

        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Environment.CurrentDirectory, UseShellExecute = false, RedirectStandardError = true,
            ArgumentList = { typeof(StockProfileSave).Assembly.Location, "--stock-save", Session.ToString(), ammo.Id.ToString() }
        };
        using var stock = Process.Start(start)!;
        var errors = await stock.StandardError.ReadToEndAsync();
        await stock.WaitForExitAsync();
        Assert.That(stock.ExitCode, Is.Zero, errors);

        Profile = Json.DeserializeFromFile<SptProfile>($"user/profiles/{Session}.json")!;
        Saves.DeleteProfileById(Session);
        Saves.AddProfile(Profile);
        await LoadGear();
        Assert.That(Items.Single(i => i.Id == ammo.Id).Upd!.StackObjectsCount, Is.EqualTo(19));
        Assert.That(Items.Any(i => i.Template == Optic), Is.False);
        var restored = await ReadCatalogue();
        Assert.That(restored.Templates, Is.EqualTo(earned.Templates));
        Assert.That(restored.Revision, Is.EqualTo(earned.Revision));
        Assert.That(restored.Receipt.RootIds, Is.EqualTo(new[] { issuedId }));
        var discard = (await Service.ReadReceipts(Session, default)).Discard!;
        Assert.That(discard.Sequence, Is.EqualTo(cleanupRequest.Sequence));
        Assert.That(discard.RequestId, Is.EqualTo(cleanupRequest.RequestId));
        Assert.That(discard.RootIds, Is.EquivalentTo(new[] { optic.Id.ToString(), issuedId }));
        var replay = await Issue(1, (Optic, 1));
        Assert.That(replay.Warnings, Is.Empty);
        Assert.That(replay.ProfileChanges[Session].Items!.NewItems, Is.Empty);
        Assert.That((await Issue(2, (Optic, 1))).Warnings, Is.Empty);
        Assert.That(Items.Count(i => i.Template == Optic), Is.EqualTo(1));
    }

    [Test]
    public async Task ConditionalCatalogueDiscoversNewGearAndOmitsTemplateListsForAKnownRevision()
    {
        Award(Magazine);
        var first = await ReadCatalogue();
        Assert.That(first.Templates, Is.EqualTo(new[] { Magazine }));
        await Issue(1, (Magazine, 1));
        var same = await ReadCatalogue(first.Revision);
        Assert.That(same.Revision, Is.EqualTo(first.Revision));
        Assert.That(same.Receipt.Sequence, Is.EqualTo(1));
        Assert.That(same.Templates, Is.Empty);
        Assert.That(same.Examined, Is.Empty);
        Assert.That(same.WeaponBuilds, Is.Empty);

        var rifle = NewItem(Rifle, Inventory.Stash!.Value, "hideout");
        Items.AddRange([rifle, NewItem(Optic, rifle.Id, "mod_scope")]);
        var router = new CatalogueRouter(Json, Http, Service);
        var response = await router.HandleStaticAsync(GearProtocol.Receipt, null, Session, "");
        using var receiptReply = JsonDocument.Parse((string)response);
        var receipts = receiptReply.RootElement.GetProperty("data").Deserialize<CatalogueResponse>()!;
        Assert.That(receipts.Revision, Is.EqualTo(first.Revision));
        Assert.That(receipts.Receipt.RootIds, Is.EqualTo(same.Receipt.RootIds));
        Assert.That(receipts.Discard, Is.Not.Null);
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain(Rifle));

        var changed = await ReadCatalogue(first.Revision);
        Assert.That(changed.Revision, Is.EqualTo(first.Revision + 1));
        Assert.That(changed.Templates, Does.Contain(Optic));
        Assert.That(changed.WeaponBuilds[Rifle], Is.Not.Empty);
        Assert.That((await ReadCatalogue()).Templates, Is.EqualTo(changed.Templates));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task RestoredLedgerIsBackfilledBeforeComparingRevisionsAndReused(bool receiptFirst)
    {
        // A restored receiver can have newly available standard parts even after the PMC lost the weapon.
        var saved = new UnlockLedger
        {
            Revision = 7,
            Templates = [Rifle],
            Receipt = new() { Sequence = 1, Lines = [new() { TemplateId = Rifle, Quantity = 1 }], RootIds = [new MongoId().ToString()] }
        };
        saved.Write(Profile);
        Profile.SptData = Json.Deserialize<SptProfile>(Json.Serialize(Profile))!.SptData;
        var extensions = Profile.SptData!.GetExtensionData();
        Assert.That(extensions[MyModInfo.MOD_GUID], Is.TypeOf<JsonElement>());

        if (receiptFirst) await Service.ReadReceipts(Session, default);
        var changed = await ReadCatalogue(saved.Revision);
        Assert.That(changed.Revision, Is.EqualTo(saved.Revision + 1));
        Assert.That(changed.WeaponBuilds[Rifle].Length, Is.GreaterThan(1));
        Assert.That(changed.Receipt.RootIds, Is.EqualTo(saved.Receipt.RootIds));
        var restored = UnlockLedger.Read(Profile);
        Assert.That(extensions[MyModInfo.MOD_GUID], Is.SameAs(restored));
        Service.Observe(Session);
        Assert.That((await ReadCatalogue(changed.Revision)).WeaponBuilds, Is.Empty);
        Assert.That(UnlockLedger.Read(Profile), Is.SameAs(restored));
    }

    [Test]
    public async Task SpecialWeaponsCannotBeEarnedOrIssued()
    {
        var specials = Templates.Items.Values.Where(t => t.Properties?.WeapClass == "specialWeapon")
            .Select(t => t.Id.ToString()).ToArray();
        Assert.That(specials, Does.Contain("66d9f1abb16d9aacf5068468")); // Special Yellow, outside the handbook category.
        foreach (var id in specials) Items.Add(NewItem(id, Inventory.Stash!.Value, "hideout"));

        Items.Add(NewItem(Magazine, Inventory.Stash!.Value, "hideout"));
        var catalogue = await ReadCatalogue();
        Assert.That(catalogue.Templates, Is.EquivalentTo(new[] { Magazine }));

        Assert.That(UnlockLedger.Read(Profile).Templates, Is.EquivalentTo(new[] { Magazine }));
        foreach (var id in specials)
            Assert.That((await Issue(1, (id, 1))).Warnings, Is.Not.Empty, id);
        Assert.That(Gear.Eligible("6275303a9f372d6ea97f9ec7"), Is.True); // M32A1 grenade launcher.
    }

    [Test]
    public async Task DebugActionsRebuildOnlyTheCatalogueAndPreserveSpawnReceipts()
    {
        Award(Magazine);
        await Issue(1, (Magazine, 1));
        var before = await ReadCatalogue();
        Items.RemoveAll(i => i.Template == Magazine);
        var stock = Callbacks(new SpawnRouter(Service));
        using var unlock = JsonDocument.Parse(GearProtocol.DebugCommand(false));
        Assert.That((await Send(stock, unlock.RootElement)).Warnings, Is.Empty);
        var all = await ReadCatalogue(before.Revision);
        Assert.That(all.Templates, Does.Contain(Optic));
        Assert.That(all.Templates, Does.Contain(Ammo));
        Assert.That(UnlockLedger.Read(Profile).Templates, Does.Not.Contain("620109578d82e67e7911abf2")); // SP-81
        Assert.That(Items.Any(i => i.Template == Magazine), Is.False);
        var box = NewItem("5c127c4486f7745625356c13", Inventory.Stash!.Value, "hideout");
        Items.AddRange([box, NewItem(Optic, box.Id, "main")]);
        using var reset = JsonDocument.Parse(GearProtocol.DebugCommand(true));
        Assert.That((await Send(stock, reset.RootElement)).Warnings, Is.Empty);
        var rebuilt = await ReadCatalogue(before.Revision);
        Assert.That(rebuilt.Revision, Is.GreaterThan(all.Revision));
        Assert.That(rebuilt.Templates, Is.EqualTo(new[] { Optic }));
        Assert.That(rebuilt.Receipt.RootIds, Is.EqualTo(before.Receipt.RootIds));
        Profile.SptData = Json.Deserialize<SptProfile>(Json.Serialize(Profile))!.SptData;
        Assert.That((await ReadCatalogue()).Templates, Is.EqualTo(rebuilt.Templates));
    }

    [Test]
    public void UnsupportedLedgerIsLeftIntactOnRead()
    {
        var extensions = Profile.SptData!.GetExtensionData();
        var raw = JsonSerializer.SerializeToElement(new { schemaVersion = 2, future = 42 });
        extensions[MyModInfo.MOD_GUID] = raw;
        Assert.ThrowsAsync<InvalidDataException>(async () => await ReadCatalogue());
        Assert.That(extensions[MyModInfo.MOD_GUID], Is.EqualTo(raw));
    }

    [Test]
    public async Task TraderStockAndProgressionCannotAddToAnExistingCatalogue()
    {
        var other = new MongoId();
        TradersDb[Traders.FENCE] = Offer(Traders.FENCE, Rifle);
        TradersDb[other] = Offer(other, Optic);
        Pmc.TradersInfo![other] = new() { LoyaltyLevel = 1, Unlocked = true };
        Pmc.TradersInfo[Traders.FENCE] = new() { LoyaltyLevel = 4, Unlocked = true };
        // Version 1 saved trader sightings and acquisitions together. Keep this old, unowned unlock.
        new UnlockLedger { Templates = [Magazine] }.Write(Profile);
        Profile.SptData = Json.Deserialize<SptProfile>(Json.Serialize(Profile))!.SptData;
        var first = await ReadCatalogue();
        Assert.That(first.Templates, Is.EqualTo(new[] { Magazine }));
        TradersDb[other] = Offer(other, Rifle, Optic);
        Pmc.TradersInfo[other].LoyaltyLevel = 4;
        Assert.That((await ReadCatalogue(first.Revision)).Revision, Is.EqualTo(first.Revision));
        Assert.That((await ReadCatalogue()).Templates, Is.EqualTo(new[] { Magazine }));
        Items.Add(NewItem(Optic, Inventory.Stash!.Value, "hideout"));
        Assert.That((await ReadCatalogue()).Templates, Is.EquivalentTo(new[] { Magazine, Optic }));
    }

    [Test]
    public async Task StockEventQueueObservesClaimThenDiscardAndSerializesAConcurrentReplay()
    {
        var mod = new Mod(Service, TestLog.For<Mod>());
        try
        {
            await mod.OnLoadAsync();
            var mail = NewItem(Optic);
            var actions = new TestRouter(
                new ItemRouteAction<BaseInteractionRequestData>("ClaimFixture", (_, _, _, _, output, _) =>
                {
                    mail.ParentId = Inventory.Stash!.Value;
                    Items.Add(mail);
                    return ValueTask.FromResult(output);
                }),
                new ItemRouteAction<BaseInteractionRequestData>("DiscardFixture", (_, _, _, _, output, _) =>
                {
                    Items.Remove(mail);
                    return ValueTask.FromResult(output);
                }));
            var stock = Callbacks(actions, new SpawnRouter(Service));
            await Send(stock, new { Action = "ClaimFixture" }, new { Action = "DiscardFixture" });
            Assert.That(Items, Does.Not.Contain(mail));
            Assert.That(UnlockLedger.Read(Profile).Templates, Does.Contain(Optic));
            using var spawn = JsonDocument.Parse(GearProtocol.SpawnCommand(1, [new() { TemplateId = Optic, Quantity = 1 }]));
            var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => Send(stock, spawn.RootElement))));
            Assert.That(results.Select(r => r.ProfileChanges[Session].Items!.NewItems!.Count), Is.EquivalentTo(new[] { 0, 1 }));
            Assert.That(Items.Count(i => i.Template == Optic), Is.EqualTo(1));

            var refused = await Send(stock, new { Action = "DiscardFixture" },
                new { Action = GearProtocol.Action, sequence = 1, lines = new[] { new { templateId = Rifle, quantity = 1 } } });
            Assert.That(refused.Warnings![0].Index, Is.EqualTo(1));

            using var assemble = JsonDocument.Parse(GearProtocol.SpawnCommand(2,
                [new() { TemplateId = Rifle, Quantity = 1, BuildParts = [new() { TemplateId = Rifle, ParentIndex = -1 }] }]));
            var locked = await Send(stock, new { Action = "ClaimFixture" }, new { Action = "DiscardFixture" }, assemble.RootElement);
            Assert.That(locked.Warnings!.Single().ErrorMessage, Is.EqualTo("This weapon build includes locked gear."));
            Assert.That(locked.Warnings![0].Index, Is.EqualTo(2));
        }
        finally { new Harmony(MyModInfo.MOD_GUID).UnpatchSelf(); }
    }
}
