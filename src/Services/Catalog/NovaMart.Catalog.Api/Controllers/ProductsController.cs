using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaMart.Catalog.Api.Http;
using NovaMart.Catalog.Application.Products;
using NovaMart.Catalog.Domain.Products;
using NovaMart.ServiceDefaults.Security;
using NovaMart.SharedKernel;
using NovaMart.SharedKernel.Messaging;

namespace NovaMart.Catalog.Api.Controllers;

// Request bodies for PUT and PATCH. The id comes from the URL, not from the body.
public sealed record UpdateProductRequest(string Name, string Category, decimal Price, int Stock);
public sealed record PatchProductRequest(string? Name, string? Category, decimal? Price, int? Stock);

// THIN CONTROLLER: translate HTTP into a command or query, then translate the result back.
[ApiController]                 // automatic model validation and binding rules
[Route("api/products")]
public sealed class ProductsController(IDispatcher dispatcher) : ControllerBase
{
    // GET: read. Safe (changes nothing) and idempotent. Filters come from the query string.
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> GetAll(
        [FromQuery] string? term, [FromQuery] string sortBy = "name", [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10, CancellationToken ct = default) // optional parameters
    {
        var filter = new ProductFilter { Term = term, SortBy = sortBy, Page = page, PageSize = pageSize };
        return Ok(await dispatcher.SendAsync(new SearchProductsQuery(filter), ct));
    }

    // QUERY: a complex, safe search with a body. POST would not tell clients it is safe to retry.
    [HttpQuery("search")]
    public async Task<ActionResult<PagedResult<ProductDto>>> Search(
        [FromBody] ProductFilter filter, CancellationToken ct) =>
        Ok(await dispatcher.SendAsync(new SearchProductsQuery(filter), ct));

    // HEAD returns the same headers as GET without a body.
    // ETAG: a fingerprint of the data. "If-None-Match" lets the server answer 304 with no body.
    [HttpGet("{id:guid}"), HttpHead("{id:guid}")] // ":guid" is a route constraint
    public async Task<ActionResult<ProductDto>> GetById(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync(new GetProductByIdQuery(id), ct);
        if (!result.IsSuccess) return this.Problem(result.Error!);

        var etag = ETagOf(result.Value!);
        Response.Headers.ETag = etag;
        if (Request.Headers.IfNoneMatch == etag) return StatusCode(StatusCodes.Status304NotModified);
        return Ok(result.Value);
    }

    // API VERSIONING by URL: v2 returns a new shape while v1 clients keep working.
    [HttpGet("/api/v2/products/{id:guid}")]
    public async Task<IActionResult> GetByIdV2(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync(new GetProductByIdQuery(id), ct);
        if (!result.IsSuccess) return this.Problem(result.Error!);

        var p = result.Value!;
        return Ok(new { p.Id, p.Name, Price = new { Amount = p.Price, p.Currency }, InStock = p.Stock > 0 });
    }

    private static string ETagOf(ProductDto dto) =>
        "\"" + Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(dto)))[..16] + "\"";

    // POST: create. NOT idempotent. 201 Created plus a Location header.
    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)] // reading is public, changing needs the Admin role
    public async Task<ActionResult<ProductDto>> Create(CreateProductCommand command, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync(command, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value) // anonymous type
            : this.Problem(result.Error!);
    }

    // PUT: full replace. Idempotent (sending it twice gives the same state).
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)] // reading is public, changing needs the Admin role
    public async Task<ActionResult<ProductDto>> Update(Guid id, UpdateProductRequest body, CancellationToken ct)
    {
        // If-Match: "only update if it is still the version I read", otherwise 412.
        var ifMatch = Request.Headers.IfMatch.ToString();
        if (ifMatch.Length > 0)
        {
            var current = await dispatcher.SendAsync(new GetProductByIdQuery(id), ct);
            if (current.IsSuccess && ETagOf(current.Value!) != ifMatch)
                return StatusCode(StatusCodes.Status412PreconditionFailed);
        }

        var command = new UpdateProductCommand(id, body.Name, body.Category, body.Price, body.Stock);
        var result = await dispatcher.SendAsync(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.Problem(result.Error!);
    }

    // PATCH: partial update.
    [HttpPatch("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)] // reading is public, changing needs the Admin role
    public async Task<ActionResult<ProductDto>> Patch(Guid id, PatchProductRequest body, CancellationToken ct)
    {
        var command = new PatchProductCommand(id, body.Name, body.Category, body.Price, body.Stock);
        var result = await dispatcher.SendAsync(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.Problem(result.Error!);
    }

    // DELETE: idempotent in effect. 204 No Content on success.
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)] // reading is public, changing needs the Admin role
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync(new DeleteProductCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.Problem(result.Error!);
    }
}
