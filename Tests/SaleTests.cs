using HarmonyLib;
using SPTarkov.Server.Core.Services.Ragfair;
using Liquidwarp.Catalogue.Server;
using NUnit.Framework;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI.Routing;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Quest;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Request;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Ragfair;
using SPTarkov.Server.Core.Models.Eft.Trade;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Routers.ItemEvents;
using SPTarkov.Server.Core.Servers.Ws;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Utils;

namespace Liquidwarp.Catalogue.Tests;

public sealed class SaleTests : ServerFixture
{
    [SetUp]
    public Task PatchEvents() => new Mod(Service, TestLog.For<Mod>()).OnLoadAsync();

    [TearDown]
    public void UnpatchEvents() => new Harmony(MyModInfo.MOD_GUID).UnpatchSelf();

    // Seed a known handbook price so the stock Fence payout can be asserted exactly.
    private sealed class ScavPrices : RagfairPriceService
    {
        internal ScavPrices() : base(TestLog.For<RagfairPriceService>(), null!, null!, null!, null!, null!, null!, null!, null!, null!) =>
            StaticPrices = new() { [Rifle] = 37580 };
    }

    private TradeItemEventRouter Trades(TradeHelper? trade = null, MailSendService? mail = null)
    {
        var trader = new TraderHelper(TestLog.For<TraderHelper>(), Globals, TradersDb, Profiles, ItemHelper, null!, Localizer, null!, new(), null!, null!);
        var fence = new FenceService(TestLog.For<FenceService>(), Globals, TradersDb, new(), null!, null!, ItemHelper, null!, Localizer, null!, Cloner);
        var controller = new TradeController(TestLog.For<TradeController>(), TradersDb, Outputs, trade!, new(),
            new(TestLog.For<RandomUtil>(), Cloner), ItemHelper, null!, null!, null!, Http, Localizer, mail!, null!,
            new() { Fence = null! }, Profiles, trader, fence, new ScavPrices(), Globals);
        return new TradeItemEventRouter(new TradeCallbacks(controller));
    }

    private TradeHelper PaidTrades()
    {
        var handbook = new HandbookHelper(TestLog.For<HandbookHelper>(), Templates, null!, Cloner);
        var trader = new TraderHelper(TestLog.For<TraderHelper>(), Globals, TradersDb, Profiles, ItemHelper, handbook, null!, null!, new(), null!, null!);
        var quests = new SellToTraderQuestHelper(TestLog.For<SellToTraderQuestHelper>(), Templates, Localizer);
        var payments = new PaymentService(TestLog.For<PaymentService>(), TradersDb, Http, handbook, trader, ItemHelper, Placement,
            Localizer, new PaymentHelper(InventoryConfig), InventoryConfig);
        var purchases = new TraderPurchasePersisterService(TestLog.For<TraderPurchasePersisterService>(), null!, new(), Profiles, Localizer, null!);
        var assorts = new TraderAssortHelper(TestLog.For<TraderAssortHelper>(), TradersDb, new(), Profiles,
            new(TestLog.For<AssortHelper>(), Localizer, null!, null!), purchases, trader, null!,
            new(TestLog.For<BattlePassAssortHelper>(), new() { Active = null!, BattlePass = null!, Perks = null!, BattlePassAssort = [] }, TradersDb, handbook, Cloner), Cloner);
        return new(TestLog.For<TradeHelper>(), trader, ItemHelper, quests, payments, null!, Localizer, Http, Placement, null!, assorts, purchases, Cloner);
    }

    private static object Sell(MongoId trader, params Item[] items) => new
    {
        Action = "TradingConfirm", type = "sell_to_trader", tid = trader.ToString(), price = 250,
        items = items.Select(i => new { id = i.Id.ToString(), count = 1 })
    };

    [Test]
    public async Task FirstPaidPurchaseUnlocksOnlyTheDeliveredGear()
    {
        const string rig = "544a5caa4bdc2d1a388b4568";
        var assort = (TradersDb[Traders.PRAPOR] = Offer(Traders.PRAPOR, rig, Optic)).Assort!;
        var offer = assort.Items[0];
        assort.Items.Add(NewItem(Magazine, offer.Id, Templates.Items[rig].Properties!.Grids!.First().Name));
        assort.BarterScheme[offer.Id] = [[new() { Template = Money.ROUBLES, Count = 250 }]];
        assort.Items[1].Upd!.StackObjectsCount = 5;
        Pmc.TradersInfo![Traders.PRAPOR] = new() { SalesSum = 0, LoyaltyLevel = 1, Standing = 0, Unlocked = true };
        var cash = NewItem(Money.ROUBLES, Inventory.Stash!.Value, "hideout");
        cash.Location = new ItemLocationOrIndex(new ItemLocation { X = 0, Y = 0 });
        cash.Upd = new() { StackObjectsCount = 1000 };
        Items.Add(cash);
        var buy = new { Action = "TradingConfirm", type = "buy_from_trader", tid = Traders.PRAPOR.ToString(),
            item_id = offer.Id.ToString(), count = 1, scheme_items = new[] { new { id = cash.Id.ToString(), count = 250 } } };
        var stock = Callbacks(Trades(PaidTrades()));

        // The rig is out of stock for the first attempt. The optic is available throughout.
        Assert.That((await Send(stock, buy)).Warnings, Is.Not.Empty);
        Assert.That(cash.Upd.StackObjectsCount, Is.EqualTo(1000));
        offer.Upd!.StackObjectsCount = 5;
        Assert.That((await Service.ReadCatalogue(Session, null, default)).Templates, Is.Empty);

        var result = await Send(stock, buy);
        Assert.That(result.Warnings, Is.Empty);
        Assert.That(cash.Upd.StackObjectsCount, Is.EqualTo(750));
        var delivered = result.ProfileChanges[Session].Items!.NewItems!;
        Assert.That(delivered.Select(i => i.Template.ToString()), Is.EquivalentTo(new[] { rig, Magazine }));
        Assert.That(UnlockLedger.Read(Profile).Templates, Is.EquivalentTo(new[] { rig, Magazine }));
        Items.RemoveAll(i => i.Template == rig || i.Template == Magazine);
        Assert.That((await Service.ReadCatalogue(Session, null, default)).Templates, Is.EquivalentTo(new[] { rig, Magazine }));
    }

    [Test]
    public async Task DirectTraderSubmissionSellsIssuedAndLootedGearAtTheQuotedPrice()
    {
        Award(Magazine);
        var issued = (await Issue(1, (Magazine, 1))).ProfileChanges[Session].Items!.NewItems!.Single();
        var box = NewItem("5c127c4486f7745625356c13", Inventory.Stash!.Value, "hideout");
        var looted = NewItem(Magazine, box.Id, "main");
        looted.Upd = new() { SpawnedInSession = true };
        var ammo = NewItem(Ammo, Inventory.Stash.Value, "hideout");
        var cash = NewItem(Money.ROUBLES, Inventory.Stash.Value, "hideout");
        cash.Upd = new() { StackObjectsCount = 1 };
        Items.AddRange([box, looted, ammo, cash]);

        TradersDb[Traders.PRAPOR] = Offer(Traders.PRAPOR);
        Pmc.TradersInfo![Traders.PRAPOR] = new() { SalesSum = 0, LoyaltyLevel = 1, Standing = 0, Unlocked = true };
        var stock = Callbacks(Trades(PaidTrades()));
        Assert.That((await Send(stock, Sell(Traders.PRAPOR, ammo, issued, box))).Warnings, Is.Empty);
        Assert.That(Items, Does.Not.Contain(issued));
        Assert.That(Items, Does.Not.Contain(box));
        Assert.That(Items, Does.Not.Contain(looted));
        Assert.That(Items, Does.Not.Contain(ammo));
        Assert.That(cash.Upd.StackObjectsCount, Is.EqualTo(251));
        Assert.That(Pmc.TradersInfo[Traders.PRAPOR].SalesSum, Is.EqualTo(250));
    }

    [Test]
    public async Task DirectFleaOffersReachSptWithTheirOriginalItems()
    {
        var box = NewItem("5c127c4486f7745625356c13", Inventory.Stash!.Value, "hideout");
        var magazine = NewItem(Magazine, Inventory.Stash.Value, "hideout");
        var medicine = NewItem("544fb45d4bdc2dee738b4568", Inventory.Stash.Value, "hideout");
        Items.AddRange([box, magazine, medicine]);
        var listings = new List<AddOfferRequestData>();
        var stock = Callbacks(new TestRouter(
            new ItemRouteAction<AddOfferRequestData>("RagFairAddOffer", (_, _, request, _, output, _) =>
            {
                listings.Add(request);
                return ValueTask.FromResult(output);
            }),
            new ItemRouteAction<BaseInteractionRequestData>("PackMagazine", (_, _, _, _, output, _) =>
            {
                magazine.ParentId = box.Id;
                return ValueTask.FromResult(output);
            })));
        object ListOffer(bool pack, params Item[] roots) => new { Action = "RagFairAddOffer", sellInOnePiece = pack,
            items = roots.Select(i => i.Id.ToString()), requirements = new[] { new { _tpl = Money.ROUBLES.ToString(), count = 800 } } };
        foreach (var request in new[] { ListOffer(false, magazine), ListOffer(false, medicine, magazine), ListOffer(true, medicine, magazine) })
            Assert.That((await Send(stock, request)).Warnings, Is.Empty);
        var mixed = await Send(stock, new { Action = "PackMagazine" }, ListOffer(false, box));
        Assert.That(mixed.Warnings, Is.Empty);
        Assert.That(magazine.ParentId, Is.EqualTo(box.Id.ToString()));
        Assert.That(listings, Has.Count.EqualTo(4));
        magazine.ParentId = Inventory.Stash.Value;
        Assert.That((await Send(stock, ListOffer(false, box))).Warnings, Is.Empty);
        Assert.That((await Send(stock, ListOffer(false, medicine))).Warnings, Is.Empty);
        Assert.That(listings.SelectMany(o => o.Items!), Is.EqualTo(new[] { magazine.Id, medicine.Id, magazine.Id, medicine.Id, magazine.Id, box.Id, box.Id, medicine.Id }));
        Assert.That(listings.All(o => o.Requirements!.Single().Count == 800), Is.True);
    }

    [Test]
    public async Task ModdedReceiverWithoutASpawnRecipeCanServeAsBarterPayment()
    {
        var tpl = new MongoId();
        Templates.Items.Add(tpl, Templates.Items[Rifle] with { Id = tpl });
        try
        {
            var receiver = NewItem(tpl, Inventory.Stash!.Value, "hideout");
            Items.Add(receiver);
            Assert.That(Gear.Eligible(tpl), Is.True);
            Assert.That(Gear.CanIssue(tpl), Is.False);
            var purchases = new List<ProcessBuyTradeRequestData>();
            var stock = Callbacks(new TestRouter(new ItemRouteAction<ProcessBaseTradeRequestData>(
                "TradingConfirm", (_, _, request, _, output, _) =>
                {
                    purchases.Add((ProcessBuyTradeRequestData)request);
                    return ValueTask.FromResult(output);
                })));
            var buy = new { Action = "TradingConfirm", type = "buy_from_trader", tid = Traders.FENCE.ToString(),
                item_id = new MongoId().ToString(), count = 1, scheme_items = new[] { new { id = receiver.Id.ToString(), count = 1 } } };
            Assert.That((await Send(stock, buy)).Warnings, Is.Empty);
            Assert.That(purchases.Single().SchemeItems!.Single().Id, Is.EqualTo(receiver.Id));
        }
        finally { Templates.Items.Remove(tpl); }
    }

    [Test]
    public async Task ScavSellAllPaysItsFullQuoteAndKeptGearUnlocks()
    {
        TradersDb[Traders.FENCE] = Offer(Traders.FENCE);
        var fence = TradersDb[Traders.FENCE].Base;
        fence.ItemsBuy = new() { IdList = [Rifle], Category = [] };
        fence.LoyaltyLevels = [new() { BuyPriceCoefficient = 50, ExchangePriceCoefficient = 0, HealPriceCoefficient = 0,
            InsurancePriceCoefficient = 0, RepairPriceCoefficient = 0, MinLevel = 0, MinStanding = 0, MinSalesSum = 0 }];
        Pmc.TradersInfo![Traders.FENCE] = new() { LoyaltyLevel = 1, Standing = 0 };
        TradersDb[Traders.FENCE].Dialogue["soldItems"] = ["test"];
        var connections = new SptWebSocketConnectionHandler(TestLog.For<SptWebSocketConnectionHandler>(), null!, Json, Profiles, []);
        var notifications = new NotificationSendHelper(TestLog.For<NotificationSendHelper>(), connections, new(Json), Saves, new(), new(), Json);
        var mail = new MailSendService(TestLog.For<MailSendService>(), Templates, new(), Saves, new(null!),
            new(TestLog.For<DialogueHelper>(), Profiles), notifications, null!, ItemHelper, Cloner);
        var stock = Callbacks(Trades(mail: mail));
        var scavEquipment = new MongoId();
        Profile.CharacterData!.ScavData = new() { Inventory = new() { Equipment = scavEquipment,
            Items = [NewItem(Rifle, scavEquipment, "FirstPrimaryWeapon")] } };
        var kept = NewItem(Optic, Inventory.Stash!.Value, "hideout");
        Items.Add(kept);
        Assert.That((await Send(stock, new { Action = "SellAllFromSavage" })).Warnings, Is.Empty);
        var reward = Profile.DialogueRecords![Traders.FENCE].Messages!.Single().Items!.Data!.Single();
        Assert.That(reward.Template, Is.EqualTo(Money.ROUBLES));
        Assert.That(reward.Upd!.StackObjectsCount, Is.EqualTo(18790));
        Assert.That(Items, Does.Contain(kept));
        Assert.That(UnlockLedger.Read(Profile).Templates, Is.EquivalentTo(new[] { Optic }));
    }
}
