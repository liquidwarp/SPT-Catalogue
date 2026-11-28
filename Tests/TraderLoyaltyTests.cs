using System.Reflection;
using Liquidwarp.BottomlessRack.Server;
using NUnit.Framework;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using Path = System.IO.Path;

namespace Liquidwarp.BottomlessRack.Tests;

public sealed class TraderLoyaltyTests : ServerFixture
{
    [Test]
    public void SettingsRunAfterTraderRegistrationAndPostLoadEdits()
    {
        var registration = typeof(ServerSettings).GetCustomAttribute<Injectable>();
        Assert.That(registration?.TypePriority, Is.GreaterThan(OnLoadOrder.PostLoad));
    }

    [TestCase(null, true)]
    [TestCase("{}", true)]
    [TestCase("""{"disableTraderCurrencyRequirements":true}""", true)]
    [TestCase("""{"disableTraderCurrencyRequirements":false}""", false)]
    [TestCase("""{"disableTraderCurrencyRequirements":"false"}""", false)]
    public void ServerSettingAppliesOnlyToTurnover(string? json, bool waiveTurnover)
    {
        var path = Path.Combine(Environment.CurrentDirectory, Session + ".json");
        if (json != null) File.WriteAllText(path, json);
        var settings = new ServerSettings(TradersDb, new(null!, Json), TestLog.For<ServerSettings>());
        // Content mods can register new IDs after BottomlessRack's services are constructed.
        var customId = new MongoId();
        TradersDb[customId] = Offer(customId, Magazine);
        var rows = TradersDb[customId].Base.LoyaltyLevels!;
        rows.AddRange([
            new() { MinSalesSum = 0, MinLevel = 1, MinStanding = 0 },
            new() { MinSalesSum = 2500, MinLevel = 28, MinStanding = 0.13, BuyPriceCoefficient = 60 }
        ]);
        TradersDb[Traders.FENCE] = Offer(Traders.FENCE);
        TradersDb[Traders.REF] = Offer(Traders.REF);
        TradersDb[Traders.REF].Base.LoyaltyLevels = null;
        var expected = rows.Select(row => row with { MinSalesSum = waiveTurnover ? 0 : row.MinSalesSum }).ToArray();

        settings.Apply(path);
        settings.Apply(path);

        Assert.That(rows, Is.EqualTo(expected));
        Assert.That(TradersDb[Traders.FENCE].Base.LoyaltyLevels, Is.Empty);
        Assert.That(TradersDb[Traders.REF].Base.LoyaltyLevels, Is.Null);
    }

    [TestCase("SPT_Data/database/traders/54cb50c76803fa8b248b4571/base.json")]
    [TestCase("user/mods/acidphantasm-scorpion/data/base.json")]
    [TestCase("user/mods/EpicRangeTime-Epic's All In One/db/TraderBadger/Base.json")]
    public async Task ShippedSettingsAllowPromotionAtZeroTurnover(string definition)
    {
        var install = Environment.GetEnvironmentVariable("BOTTOMLESSRACK_TEST_SPT_PATH")!;
        var path = Path.Combine(install, "SPT_Runtime", definition);
        if (definition.StartsWith("user/") && !File.Exists(path)) Assert.Ignore($"Optional fixture missing: {definition}");
        var trader = Json.DeserializeFromFile<TraderBase>(path)!;
        var id = trader.Id;
        TradersDb[id] = Offer(id, Magazine) with { Base = trader };
        var assort = TradersDb[id].Assort;
        assort.LoyalLevelItems[assort.Items.Single().Id] = 2;
        var ll2 = trader.LoyaltyLevels![1];
        var requiredXp = Globals.Configuration.Exp.Level.ExperienceTable.Take(ll2.MinLevel!.Value).Sum(row => row.Experience);
        Pmc.Info!.Experience = requiredXp;
        var info = Pmc.TradersInfo![id] = new() { SalesSum = 0, Standing = ll2.MinStanding, Unlocked = trader.UnlockedByDefault };
        var helper = new TraderHelper(TestLog.For<TraderHelper>(), Globals, TradersDb, Profiles, null!, null!, null!, new(), null!, null!);
        var offers = new AssortHelper(TestLog.For<AssortHelper>(), Localizer);
        helper.GetAllTraders(Session);
        Assert.That(info.LoyaltyLevel, Is.EqualTo(1));
        Assert.That(offers.StripLockedLoyaltyAssort(Pmc, id, Cloner.Clone(assort)!).Items, Is.Empty);

        await new ServerSettings(TradersDb, new(null!, Json), TestLog.For<ServerSettings>()).OnLoadAsync();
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
