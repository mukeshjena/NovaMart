namespace NovaMart.SharedKernel;

// A domain event records something that already happened, e.g. "product was created".
// It is a "marker interface": it has a contract name but no behaviour of its own.
public interface IDomainEvent
{
    DateTime OccurredAtUtc { get; }
}
