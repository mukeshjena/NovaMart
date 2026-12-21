namespace NovaMart.SharedKernel;

// A domain event records something that already happened, e.g. "product was created".
public interface IDomainEvent
{
    DateTime OccurredAtUtc { get; }
}