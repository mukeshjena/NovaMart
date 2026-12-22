namespace NovaMart.SharedKernel;

// OOP - ABSTRACTION: "abstract" means you can never create a plain Entity, only a child of it.
// GENERICS: TId lets one class work with Guid, int or long ids, with compile-time type safety.
public abstract class Entity<TId> where TId : notnull
{
    // ENCAPSULATION: anyone can read Id, only this class and its children can set it.
    public TId Id { get; protected init; }

    protected Entity(TId id) => Id = id;

    // POLYMORPHISM (overriding): two entities are equal when type and Id match,
    // not when they are the same object in memory.
    public override bool Equals(object? obj) =>
        obj is Entity<TId> other && other.GetType() == GetType() && other.Id.Equals(Id);

    // Rule: if you override Equals, override GetHashCode too (Dictionary and HashSet use it).
    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
