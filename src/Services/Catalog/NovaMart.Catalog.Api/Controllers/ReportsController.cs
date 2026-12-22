using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaMart.Catalog.Application.Reports;
using NovaMart.ServiceDefaults.Security;

namespace NovaMart.Catalog.Api.Controllers;

public sealed record AdjustStockRequest(int Delta);

[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/reports")]
public sealed class ReportsController(ICatalogReports reports) : ControllerBase
{
    [HttpGet("category-stock")]
    public async Task<IActionResult> CategoryStock(CancellationToken ct) => Ok(await reports.CategoryStockAsync(ct));

    [HttpGet("low-stock")]
    public async Task<IActionResult> LowStock(int threshold = 10, CancellationToken ct = default) =>
        Ok(await reports.LowStockAsync(threshold, ct));

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct) => Ok(await reports.DashboardAsync(ct));

    [HttpPost("import")]
    public async Task<IActionResult> Import(List<ImportRow> rows, CancellationToken ct) =>
        Ok(new { affected = await reports.ImportAsync(rows, ct) });

    [HttpPost("stock/{id:guid}")]
    public async Task<IActionResult> Adjust(Guid id, AdjustStockRequest body, CancellationToken ct) =>
        Ok(new { stock = await reports.AdjustStockAsync(id, body.Delta, ct) });

    [HttpPost("seed-performance")]
    public async Task<IActionResult> Seed(int count = 50_000, CancellationToken ct = default) =>
        Ok(new { milliseconds = await reports.SeedPerformanceRowsAsync(count, ct) });
}
