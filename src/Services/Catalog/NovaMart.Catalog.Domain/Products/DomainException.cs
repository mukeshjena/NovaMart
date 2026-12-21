namespace NovaMart.Catalog.Domain.Products;

// A broken business rule. The API layer turns it into HTTP 400.
public sealed class DomainException(string message) : Exception(message);