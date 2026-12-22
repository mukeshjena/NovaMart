using NovaMart.SharedKernel;

namespace NovaMart.Catalog.Domain.Products;

public sealed record ProductCreated(Guid ProductId, DateTime OccurredAtUtc) : IDomainEvent;
public sealed record ProductPriceChanged(Guid ProductId, Money OldPrice, Money NewPrice, DateTime OccurredAtUtc) : IDomainEvent;
