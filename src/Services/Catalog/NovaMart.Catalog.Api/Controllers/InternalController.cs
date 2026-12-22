using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using NovaMart.Catalog.Application.Reports;
using NovaMart.ServiceDefaults.Filters;

namespace NovaMart.Catalog.Api.Controllers;

// RESULT FILTER: runs just before and after the result is written.
public sealed class NoStoreAttribute : ResultFilterAttribute
{
    public override void OnResultExecuting(ResultExecutingContext context) =>
        context.HttpContext.Response.Headers.CacheControl = "no-store";
}

// MACHINE-TO-MACHINE endpoint protected by an API key (authorization filter), not by a user token.
// Filter order: authorization, resource, action, exception (on errors), result.
[ApiController]
[ApiKey]
[NoStore]
[Route("api/internal")]
public sealed class InternalController(ICatalogReports reports) : ControllerBase
{
    [HttpGet("stock-summary")]
    public async Task<IActionResult> StockSummary(CancellationToken ct) => Ok(await reports.CategoryStockAsync(ct));
}
