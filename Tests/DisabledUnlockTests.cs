using System.Text.Json;
using System.Text.Json.Nodes;
using Liquidwarp.Catalogue.Server;
using NUnit.Framework;
using SPTarkov.Common.Extensions;
using SPTarkov.Server.Core.DisabledModdedContent;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Services.Profile;

namespace Liquidwarp.Catalogue.Tests;

public sealed class DisabledUnlockTests : ServerFixture
{
    private const string Key = MyModInfo.MOD_GUID;

    private void Process(bool purge = false)
    {
        Profile.CharacterData!.ScavData ??= new() { Info = new() };
        var helper = new DisabledModdedItemHelper(Templates, ItemHelper);
        var handler = new DisabledUnlockHandler(helper, TestLog.For<DisabledUnlockHandler>());
        var notifications = new NotificationSendHelper(TestLog.For<NotificationSendHelper>(),
            new(null!, Localizer, Json, Profiles, []), new(Json), Saves, new(), new(), Json);
        var mail = new MailSendService(TestLog.For<MailSendService>(), Templates, new(), Saves, new(null!),
            new(TestLog.For<DialogueHelper>(), Profiles), notifications, Localizer, ItemHelper, Cloner);
        var config = CoreConfig with { Fixes = CoreConfig.Fixes with { PurgeDisabledModdedContent = purge } };
        var service = new DisabledModdedContentService([handler], helper, Saves, mail, new(), config,
            Localizer, TestLog.For<DisabledModdedContentService>());
        service.ProcessProfile(Session, Profile);
        Assert.That(Saves.IsProfileInvalidOrUnloadable(Session), Is.False);
    }

    private HashSet<string>? Stored => new DisabledModdedContentContext(Profile, 0).GetSection<HashSet<string>>(Key);

    [Test]
    public void MissingUnlocksSurviveSavesAndOnlyStillMissingOnesArePurged()
    {
        var first = new MongoId();
        var second = new MongoId();
        var receiver = Templates.Items[Rifle] with { Id = first };
        var optic = Templates.Items[Optic] with { Id = second };
        Profile.DisabledModdedContent = new() { ["other"] = JsonNode.Parse("[1]")! };
        new UnlockLedger
        {
            Templates = [Magazine, first, second], Revision = 3,
            Receipt = new() { Sequence = 7, Lines = [new() { TemplateId = first, Quantity = 1 }] },
            Discard = new() { Sequence = 2 }
        }.Write(Profile);
        try
        {
            Templates.Items.Add(second, optic);
            Process();
            Assert.That(Stored, Is.EquivalentTo(new[] { first.ToString() }));
            Assert.That(Profile.DialogueRecords!.Single().Value.Messages!.Single().Text, Does.Contain("Catalogue unlocks: 1"));
            Templates.Items.Remove(second);
            Process();
            Assert.That(Stored, Is.EquivalentTo(new[] { first.ToString(), second.ToString() }));
            Assert.That(UnlockLedger.Read(Profile).Templates, Is.EquivalentTo(new[] { Magazine }));

            Profile = Json.Deserialize<SptProfile>(Json.Serialize(Profile))!;
            Saves.DeleteProfileById(Session);
            Saves.AddProfile(Profile);
            Process();
            Assert.That(Profile.DialogueRecords!.Single().Value.Messages, Has.Count.EqualTo(2));
            Assert.That(UnlockLedger.Read(Profile).Revision, Is.EqualTo(5));

            Templates.Items.Add(first, receiver);
            Process(purge: true);
            Assert.That(Stored, Is.Null);
            Assert.That(Profile.DisabledModdedContent!.Keys, Is.EquivalentTo(new[] { "other" }));
            Assert.That(Profile.DialogueRecords!.Single().Value.Messages!.Last().Text,
                Does.Contain("Back in your profile").And.Contain("Removed"));
            Templates.Items.Add(second, optic);
            Process();
            var ledger = UnlockLedger.Read(Profile);
            Assert.That(ledger.Templates, Is.EquivalentTo(new[] { Magazine, first.ToString() }));
            Assert.That(ledger.Revision, Is.EqualTo(6));
            Assert.That(ledger.Receipt.Sequence, Is.EqualTo(7));
            Assert.That(ledger.Receipt.Lines.Single().TemplateId, Is.EqualTo(first.ToString()));
            Assert.That(ledger.Discard.Sequence, Is.EqualTo(2));
        }
        finally
        {
            Templates.Items.Remove(first);
            Templates.Items.Remove(second);
        }
    }

    [Test]
    public void ReturningWeaponStillReconcilesStandardPartsOnFirstRead()
    {
        Profile.DisabledModdedContent = new() { [Key] = new JsonArray(Rifle) };
        Process();
        Assert.That(Profile.DisabledModdedContent, Is.Null);
        Assert.That(UnlockLedger.Read(Profile).Templates, Is.EquivalentTo(new[] { Rifle }));
        Service.Observe(Session);
        Assert.That(UnlockLedger.Read(Profile).Templates.Count, Is.GreaterThan(1));
    }

    [Test]
    public async Task ResetClearsStoredUnlocksEvenWhenActiveCatalogueIsEmpty()
    {
        new UnlockLedger { Templates = [new MongoId()] }.Write(Profile);
        Process();
        Assert.That(Stored, Has.Count.EqualTo(1));
        using var reset = JsonDocument.Parse(GearProtocol.DebugCommand(true));
        Assert.That((await Send(Callbacks(new SpawnRouter(Service)), reset.RootElement)).Warnings, Is.Empty);
        var saved = Json.DeserializeFromFile<SptProfile>($"user/profiles/{Session}.json")!;
        Assert.That(saved.DisabledModdedContent?.ContainsKey(Key), Is.Not.True);
        Assert.That(UnlockLedger.Read(saved).Templates, Is.Empty);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void UnreadableDataDoesNotInvalidateProfileOrGetPurged(bool futureLedger)
    {
        var entry = futureLedger ? JsonSerializer.SerializeToElement(new { schemaVersion = 99 })
            : JsonSerializer.SerializeToElement(new UnlockLedger { Templates = [new MongoId()] });
        Profile.SptData!.GetExtensionData()[Key] = entry;
        Profile.DisabledModdedContent = new() { [Key] = futureLedger ? new JsonArray(Optic) : new JsonObject() };
        var before = Json.Serialize(Profile.DisabledModdedContent);
        Process(purge: true);
        Assert.That(Json.Serialize(Profile.DisabledModdedContent), Is.EqualTo(before));
        Assert.That(Profile.SptData!.GetExtensionData()[Key], Is.EqualTo(entry));
        Assert.That(Profile.DialogueRecords, Is.Null.Or.Empty);
    }
}
