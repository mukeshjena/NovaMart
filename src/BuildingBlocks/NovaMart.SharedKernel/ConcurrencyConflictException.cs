namespace NovaMart.SharedKernel;

// OPTIMISTIC CONCURRENCY: somebody else changed the row after we read it.
// Our own exception type keeps EF Core types out of the upper layers.
public sealed class ConcurrencyConflictException(string message) : Exception(message);
