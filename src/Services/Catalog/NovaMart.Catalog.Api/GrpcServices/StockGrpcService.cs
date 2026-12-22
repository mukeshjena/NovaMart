using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.SignalR;
using NovaMart.Catalog.Api.Hubs;
using NovaMart.Catalog.Application.Products;
using NovaMart.Catalog.Application.Reports;
using NovaMart.Contracts.Grpc;
using NovaMart.SharedKernel;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Api.GrpcServices;

// gRPC SERVER. The base class is generated from stock.proto. Internal traffic only (never exposed publicly).
// Stock changes need SQL persistence (Catalog:Persistence = EfCore or AdoNet).
public sealed class StockGrpcService(
    IDispatcher dispatcher, ICatalogReports reports, IHubContext<StockHub, IStockClient> hub) : Stock.StockBase
{
    public override Task<StockReply> Reserve(StockRequest request, ServerCallContext context) =>
        ChangeAsync(request, -request.Quantity, context.CancellationToken);

    public override Task<StockReply> Release(StockRequest request, ServerCallContext context) =>
        ChangeAsync(request, request.Quantity, context.CancellationToken);

    private async Task<StockReply> ChangeAsync(StockRequest request, int delta, CancellationToken ct)
    {
        if (!Guid.TryParse(request.ProductId, out var id) || request.Quantity <= 0) // safe parsing + out
            return new StockReply { Error = "Invalid request." };

        var product = await dispatcher.SendAsync(new GetProductByIdQuery(id), ct);
        if (!product.IsSuccess) return new StockReply { Error = product.Error!.Message };

        try
        {
            if (product.Value!.Type != "Digital")
            {
                var stock = await reports.AdjustStockAsync(id, delta, ct); // the locking stored procedure
                await hub.Clients.All.StockChanged(id, stock);             // live update to every browser
            }
        }
        catch (BusinessRuleException ex)
        {
            return new StockReply { Error = ex.Message };
        }

        return new StockReply
        {
            Success = true,
            Name = product.Value.Name,
            UnitPrice = product.Value.Price.ToString(CultureInfo.InvariantCulture)
        };
    }
}
