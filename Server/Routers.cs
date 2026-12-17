using System.Text.Json.Serialization;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.DI.Routing;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Request;
using SPTarkov.Server.Core.Utils;

namespace Liquidwarp.Catalogue.Server;

public record SpawnRequest : BaseInteractionRequestData
{
    [JsonPropertyName("sequence")] public long Sequence { get; set; }
    [JsonPropertyName("lines")] public SpawnLine[]? Lines { get; set; }
}

internal sealed record CatalogueRequest([property: JsonPropertyName("knownRevision")] int? KnownRevision) : EmptyRequestData;

public record DiscardRequest : BaseInteractionRequestData
{
    [JsonPropertyName("sequence")] public long Sequence { get; set; }
    [JsonPropertyName("requestId")] public string? RequestId { get; set; }
}

[Injectable(TypePriority = OnLoadOrder.Routers + 1)]
public class CatalogueRouter(JsonUtil json, HttpResponseUtil http, GearService gear) : StaticRouter(json,
[
    // SPT supplies EmptyRequestData for a bodyless GET on this same route.
    new RouteAction(GearProtocol.Catalogue, async (_, request, id, _, ct) =>
        http.GetBody(await gear.ReadCatalogue(id, (request as CatalogueRequest)?.KnownRevision, ct)), typeof(CatalogueRequest)),
    new RouteAction<EmptyRequestData>(GearProtocol.Receipt, async (_, _, id, _, ct) => http.GetBody(await gear.ReadReceipts(id, ct)))
]);

[Injectable(TypePriority = OnLoadOrder.Routers + 1)]
public class SpawnRouter(GearService gear) : ItemEventRouter(
[
    new ItemRouteAction<SpawnRequest>(GearProtocol.Action, (_, pmc, request, id, output, ct) => gear.Spawn(id, pmc, request, output, ct)),
    new ItemRouteAction<SpawnRequest>(GearProtocol.Assemble, (_, pmc, request, id, output, ct) => gear.Spawn(id, pmc, request, output, ct)),
    new ItemRouteAction<DiscardRequest>(GearProtocol.Discard, (_, pmc, request, id, output, ct) => gear.Discard(id, pmc, request, output, ct)),
    new ItemRouteAction<BaseInteractionRequestData>(GearProtocol.UnlockAll, (_, pmc, _, id, output, _) => gear.ChangeCatalogue(id, pmc, false, output)),
    new ItemRouteAction<BaseInteractionRequestData>(GearProtocol.ResetCatalogue, (_, pmc, _, id, output, _) => gear.ChangeCatalogue(id, pmc, true, output))
]);
