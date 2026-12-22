using NovaMart.SharedKernel;

namespace NovaMart.Catalog.Domain.Products;

// INHERITANCE: the shared error handler only needs to know the base class.
public sealed class DomainException(string message) : BusinessRuleException(message);
