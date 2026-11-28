using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Liquidwarp.BottomlessRack.Server;

[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.PostLoad)]
public sealed class CirculateQuest(TemplateTable templates, LocaleTable locales, ISptLogger<CirculateQuest> log) : IOnLoad
{
    private const string SaleCondition = "666973ee1d80fbbbfeaf46c9";
    private static readonly MongoId QuestId = GearProtocol.CirculateQuestId;
    private static readonly MongoId ConditionId = GearProtocol.CirculateConditionId;
    private HashSet<string>? _models;
    private double? _saleGoal;

    public Task OnLoadAsync(CancellationToken ct = default)
    {
        templates.Quests.TryGetValue(QuestId, out var quest);
        var condition = quest?.Conditions.AvailableForFinish?.Find(c => c.Id == SaleCondition && c.ConditionType == "SellItemToTrader");
        var models = condition?.Target?.List?.ToHashSet();
        if (condition == null || models == null || models.Count < GearProtocol.CirculateGoal)
        {
            log.Warning("Circulate's sale objective is missing or has too few models for the catalogue objective.");
            return Task.CompletedTask;
        }

        _models = models;
        _saleGoal = condition.Value;
        condition.Id = ConditionId;
        condition.Value = GearProtocol.CirculateGoal;
        condition.Target = new([], null);
        foreach (var (language, locale) in locales.Global)
            locale.AddTransformer(data =>
            {
                if (data != null) data[GearProtocol.CirculateConditionId] = ObjectiveText(language);
                return data;
            });
        return Task.CompletedTask;
    }

    private static string ObjectiveText(string language) => language switch
    {
        "ch" => "在装备目录中解锁不同型号的背包或战术胸挂",
        "cz" => "Odemkni v katalogu různé modely batohů nebo taktických vest",
        "es" or "es-mx" => "Desbloquea distintos modelos de mochilas o chalecos tácticos en tu catálogo",
        "fr" => "Débloquez différents modèles de sacs à dos ou de gilets tactiques dans votre catalogue",
        "ge" => "Schalte verschiedene Rucksack- oder Tragesystemmodelle in deinem Katalog frei",
        "hu" => "Oldj fel különböző hátizsákokat vagy taktikai mellényeket a katalógusodban",
        "it" => "Sblocca diversi modelli di zaini o gilet tattici nel tuo catalogo",
        "jp" => "カタログで異なるモデルのバックパックまたはタクティカルリグをアンロックする",
        "kr" => "카탈로그에서 다양한 배낭 또는 전술 조끼 모델 잠금 해제",
        "pl" => "Odblokuj w katalogu różne modele plecaków lub kamizelek taktycznych",
        "po" => "Desbloqueie diferentes modelos de mochilas ou coletes táticos no catálogo",
        "ro" => "Deblochează diferite modele de rucsacuri sau veste tactice în catalog",
        "ru" => "Открыть в каталоге разные модели рюкзаков или разгрузок",
        "sk" => "Odomkni v katalógu rôzne modely batohov alebo taktických viest",
        "tu" => "Kataloğunda farklı sırt çantası veya taktik yelek modellerinin kilidini aç",
        _ => "Unlock different backpack or tactical rig models in your catalogue"
    };

    private static QuestStatus? Active(PmcData pmc) => pmc.Quests?.Find(q => q.QId == QuestId &&
        q.Status is QuestStatusEnum.Started or QuestStatusEnum.AvailableForFinish);

    private int Count(UnlockLedger ledger) => Math.Min(GearProtocol.CirculateGoal, _models!.Count(ledger.Templates.Contains));

    internal void Sync(PmcData pmc, UnlockLedger ledger)
    {
        if (_models == null || Active(pmc) is not { } quest) return;
        var counters = pmc.TaskConditionCounters ??= [];
        if (!counters.TryGetValue(ConditionId, out var counter))
        {
            // Preserve a turn-in earned before the objective was replaced.
            var earnedSaleTurnIn = quest.Status == QuestStatusEnum.AvailableForFinish ||
                counters.GetValueOrDefault(SaleCondition)?.Value >= _saleGoal;
            if (earnedSaleTurnIn && !(quest.CompletedConditions ??= []).Contains(SaleCondition))
                quest.CompletedConditions.Add(SaleCondition);
            counters[ConditionId] = counter = new() { Id = ConditionId, SourceId = QuestId, Type = "SellItemToTrader" };
        }
        counter.Value = quest.CompletedConditions?.Contains(SaleCondition) == true ? GearProtocol.CirculateGoal : Count(ledger);
    }

    internal int? Progress(PmcData pmc, UnlockLedger ledger)
    {
        if (_models == null) return null;
        var quest = pmc.Quests?.Find(q => q.QId == QuestId);
        if (quest?.Status == QuestStatusEnum.Success || quest?.CompletedConditions?.Contains(SaleCondition) == true)
            return GearProtocol.CirculateGoal;
        return Count(ledger);
    }

    internal bool RejectCompletion(PmcData pmc, UnlockLedger ledger) => _models != null &&
        (Active(pmc) == null || Progress(pmc, ledger) != GearProtocol.CirculateGoal);
}
