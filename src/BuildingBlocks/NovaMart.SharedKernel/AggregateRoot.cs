namespace NovaMart.SharedKernel;

// OOP - INHERITANCE: AggregateRoot gets Id and equality from Entity and adds domain events.
public abstract class AggregateRoot<TId> : Entity<TId> where TId : notnull
{
    // COLLECTION - Queue<T> is FIFO (first in, first out): events are handled in the order raised.
    private readonly Queue<IDomainEvent> _domainEvents = new();

    protected AggregateRoot(TId id) : base(id) { } // "base" calls the parent constructor

    // "protected": only the entity itself may say that something happened to it.
    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Enqueue(domainEvent);

    // TryDequeue uses an "out" parameter to hand back the item and returns false when empty.
    public bool TryDequeueEvent(out IDomainEvent? domainEvent) => _domainEvents.TryDequeue(out domainEvent);

    // Used after loading from a database: loading is not "creating", so no event should remain.
    public void ClearEvents() => _domainEvents.Clear();
}
