using Microsoft.Extensions.Logging.Abstractions;
using NovaMart.Catalog.Application.Products;
using NovaMart.Catalog.Infrastructure.Persistence;
using NovaMart.SharedKernel;

namespace NovaMart.Tests;

// The handler depends on an INTERFACE, so the test can give it an in-memory "fake" repository.
public sealed class CreateProductHandlerTests
{
    private readonly CreateProductHandler _handler =
        new(new InMemoryProductRepository(), NullLogger<CreateProductHandler>.Instance);

    [Fact]
    public async Task Duplicate_sku_returns_conflict()
    {
        var command = new CreateProductCommand("Another stand", "LAP-STD", "Accessories", 10, 1, "Physical", 1);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Conflict, result.Error!.Type);
    }

    [Fact]
    public void Validator_reports_every_problem()
    {
        var errors = new CreateProductValidator()
            .Validate(new CreateProductCommand("", "", "", 0, -1, "Other", null))
            .ToList();

        Assert.Equal(6, errors.Count);
    }
}
