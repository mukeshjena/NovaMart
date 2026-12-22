namespace NovaMart.Catalog.Domain.Products;

// VALUE OBJECT as a "record struct": a VALUE TYPE, copied on assignment and compared by content.
// (A class is a REFERENCE TYPE: assignment copies only the reference.)
public readonly record struct Money
{
    public decimal Amount { get; }   // always use decimal for money, never float or double
    public string Currency { get; }

    private Money(decimal amount, string currency) => (Amount, Currency) = (amount, currency); // tuple

    // FACTORY METHOD: the only way in, so an invalid Money cannot be built through it.
    public static Money Of(decimal amount, string currency = "INR")
    {
        if (amount < 0) throw new DomainException("Amount cannot be negative.");
        return new Money(decimal.Round(amount, 2), currency.ToUpperInvariant());
    }

    // OPERATOR OVERLOADING
    public static Money operator +(Money left, Money right) =>
        left.Currency == right.Currency
            ? Of(left.Amount + right.Amount, left.Currency)
            : throw new DomainException("Cannot add different currencies.");
}
