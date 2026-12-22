using Microsoft.AspNetCore.SignalR;

namespace NovaMart.Catalog.Api.Hubs;

// SIGNALR: the server pushes messages to browsers over a WebSocket (with fallbacks).
public interface IStockClient
{
    Task StockChanged(Guid productId, int stock); // STRONGLY TYPED client method
}

public sealed class StockHub : Hub<IStockClient>;
