using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaMart.Ordering.Api.Data;
using NovaMart.Ordering.Api.Services;
using NovaMart.ServiceDefaults.Filters;
using NovaMart.ServiceDefaults.Security;

namespace NovaMart.Ordering.Api.Controllers;

public sealed record PlaceOrderRequest(List<OrderLine> Lines);
public sealed record OrderDto(Guid Id, string Status, decimal Total, DateTime CreatedAtUtc, IEnumerable<OrderLineDto> Items);
public sealed record OrderLineDto(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity);

[ApiController]
[Authorize]                       // every action needs a logged-in user
[Route("api/orders")]
public sealed class OrdersController(OrderService orders, OrderingDbContext db) : ControllerBase
{
    [HttpPost]
    [Idempotent]                  // resource filter: a double click does not create two orders
    public async Task<ActionResult<OrderDto>> Place(PlaceOrderRequest body, CancellationToken ct)
    {
        var order = await orders.PlaceAsync(User.UserId(), User.FindFirstValue("email")!, body.Lines, ct);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, ToDto(order));
    }

    // KEYSET PAGING: "give me orders older than the last one I saw". Fast on any page.
    [HttpGet]
    public async Task<IEnumerable<OrderDto>> Mine(DateTime? before, int take = 20, CancellationToken ct = default)
    {
        var userId = User.UserId();
        var list = await db.Orders.AsNoTracking()
            .Include(o => o.Items).AsSplitQuery()          // two queries, no duplicated parent rows
            .Where(o => o.UserId == userId && (before == null || o.CreatedAtUtc < before))
            .OrderByDescending(o => o.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 100))
            .ToListAsync(ct);
        return list.Select(ToDto);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderDto>> GetById(Guid id, CancellationToken ct)
    {
        var userId = User.UserId();   // filter by owner: prevents reading other people's orders (IDOR)
        var order = await db.Orders.AsNoTracking().Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId, ct);
        return order is null ? NotFound() : ToDto(order);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct) =>
        await orders.CancelAsync(id, User.UserId(), ct) ? NoContent() : NotFound();

    private static OrderDto ToDto(Order o) => new(o.Id, o.Status.ToString(), o.Total, o.CreatedAtUtc,
        o.Items.Select(i => new OrderLineDto(i.ProductId, i.ProductName, i.UnitPrice, i.Quantity)));
}
