using System.Reflection;
using Liquidwarp.Catalogue.Server;
using NUnit.Framework;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using Path = System.IO.Path;

namespace Liquidwarp.Catalogue.Tests;

public sealed class TraderLoyaltyTests : ServerFixture
{
    [Test]
    public void SettingsRunAfterTraderRegistrationAndPostLoadEdits()
    {
        var registration = typeof(ServerSettings).GetCustomAttribute<Injectable>();
        Assert.That(registration?.TypePriority, Is.GreaterThan(OnLoadOrder.PostLoad));
        Assert.That(registration?.TypePriority, Is.LessThan(typeof(GearDefinitions).GetCustomAttribute<Injectable>()!.TypePriority));
    }

    [Test]
    public void MissingSettingsFileThrows()
    {
        var path = Path.Combine(Environment.CurrentDirectory, Session + ".json");
        Assert.That(() => Settings.Apply(path), Throws.TypeOf<FileNotFoundException>()
            .With.Property(nameof(FileNotFoundException.FileName)).EqualTo(path));
    }

    [TestCase("{")]
    [TestCase("null")]
    [TestCase("[]")]
    [TestCase("""{"disableTraderCurrencyRequirements":"false"}""")]
    [TestCase("""{"restoreUnlockedItems":"true"}""")]
    [TestCase("""{"categories":null}""")]
    [TestCase("""{"unlockThresholds":null}""")]
    [TestCase("""{"unlockThresholds":{"ammoStacks":0}}""")]
    [TestCase("""{"unlockThresholds":{"consumableStacks":-1}}""")]
    [TestCase("""{"unlockThresholds":{"consumableStacks":1.5}}""")]
    [TestCase("""{"categories":{"gear":"false"}}""")]
    public void MalformedSettingsThrowWithFilePath(string json)
    {
        var path = Path.Combine(Environment.CurrentDirectory, Session + ".json");
        File.WriteAllText(path, json);
        Assert.That(() => Settings.Apply(path), Throws.TypeOf<InvalidDataException>().With.Message.Contains(path));
    }

    [TestCase("{}", true)]
    [TestCase("""{"disableTraderCurrencyRequirements":true}""", true)]
    [TestCase("""{"disableTraderCurrencyRequirements":false}""", false)]
    public void ServerSettingAppliesOnlyToTurnover(string json, bool waiveTurnover)
    {
        var path = Path.Combine(Environment.CurrentDirectory, Session + ".json");
        File.WriteAllText(path, json);
        // Content mods can register new IDs after Catalogue's services are constructed.
        var customId = new MongoId();
        TradersDb[customId] = Offer(customId, Magazine);
        var rows = TradersDb[customId].Base.LoyaltyLevels!;
        var first = new TraderLoyaltyLevel
        {
            MinSalesSum = 0, MinLevel = 1, MinStanding = 0, BuyPriceCoefficient = 0, ExchangePriceCoefficient = 0,
            HealPriceCoefficient = 0, InsurancePriceCoefficient = 0, RepairPriceCoefficient = 0
        };
        rows.Add(first);
        rows.Add(first with { MinSalesSum = 2500, MinLevel = 28, MinStanding = 0.13, BuyPriceCoefficient = 60 });
        TradersDb[Traders.FENCE] = Offer(Traders.FENCE);
        TradersDb[Traders.REF] = Offer(Traders.REF);
        TradersDb[Traders.REF].Base.LoyaltyLevels = null;
        var expected = rows.Select(row => row with { MinSalesSum = waiveTurnover ? 0 : row.MinSalesSum }).ToArray();

        Settings.Apply(path);
        Settings.Apply(path);

        Assert.That(rows, Is.EqualTo(expected));
        Assert.That(TradersDb[Traders.FENCE].Base.LoyaltyLevels, Is.Empty);
        Assert.That(TradersDb[Traders.REF].Base.LoyaltyLevels, Is.Null);
    }

    [Test]
    public async Task ShippedSettingsAllowPraporPromotionAtZeroTurnover()
    {
        var install = Environment.GetEnvironmentVariable("CATALOGUE_TEST_SPT_PATH")!;
        var path = Path.Combine(install, $"SPT_Runtime/SPT_Data/database/traders/{Traders.PRAPOR}/base.json");
        var trader = Json.DeserializeFromFile<TraderBase>(path)!;
        var id = trader.Id;
        TradersDb[id] = Offer(id, Magazine) with { Base = trader };
        var assort = TradersDb[id].Assort;
        assort.LoyalLevelItems[assort.Items.Single().Id] = 2;
        var ll2 = trader.LoyaltyLevels![1];
        var requiredXp = Globals.Configuration.Exp.Level.ExperienceTable.Take(ll2.MinLevel).Sum(row => row.Experience);
        Pmc.Info!.Experience = requiredXp;
        var info = Pmc.TradersInfo![id] = new() { SalesSum = 0, Standing = ll2.MinStanding, Unlocked = trader.UnlockedByDefault };
        var helper = new TraderHelper(TestLog.For<TraderHelper>(), Globals, TradersDb, Profiles, ItemHelper, null!, null!, null!, new(), null!, null!);
        var offers = new AssortHelper(TestLog.For<AssortHelper>(), Localizer, null!, null!);
        helper.GetAllTraders(Session);
        var meetsStockTurnover = ll2.MinSalesSum == 0;
        Assert.That(info.LoyaltyLevel, Is.EqualTo(meetsStockTurnover ? 2 : 1));
        Assert.That(offers.StripLockedLoyaltyAssort(Pmc, id, Cloner.Clone(assort)!).Items,
            Has.Count.EqualTo(meetsStockTurnover ? 1 : 0));

        await Settings.OnLoadAsync();
        var returned = helper.GetAllTraders(Session).Single();
        Assert.That(returned.LoyaltyLevels!.All(row => row.MinSalesSum == 0), Is.True);
        Assert.That(info.LoyaltyLevel, Is.EqualTo(2));
        Assert.That(offers.StripLockedLoyaltyAssort(Pmc, id, Cloner.Clone(assort)!).Items, Has.Count.EqualTo(1));
        Assert.That(info.SalesSum, Is.Zero);
        Assert.That(info.Unlocked, Is.EqualTo(trader.UnlockedByDefault));

        Pmc.Info.Experience = requiredXp - 1;
        helper.GetAllTraders(Session);
        Assert.That(info.LoyaltyLevel, Is.EqualTo(1));
        Pmc.Info.Experience = requiredXp;
        info.Standing -= 0.01;
        helper.GetAllTraders(Session);
        Assert.That(info.LoyaltyLevel, Is.EqualTo(1));
    }
}
