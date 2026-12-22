using NovaMart.SharedKernel;

namespace NovaMart.Catalog.Domain.Products;

// The four pillars of OOP are all visible here:
// ABSTRACTION  - Product is abstract: "a product" must be physical or digital.
// INHERITANCE  - PhysicalProduct and DigitalProduct reuse everything below.
// ENCAPSULATION - setters are private; state changes only through methods that check rules.
// POLYMORPHISM - each child answers CalculateShippingCost() in its own way.
public abstract class Product : AggregateRoot<Guid>
{
    public string Name { get; private set; } = string.Empty;
    public string Sku { get; }                       // read-only after construction
    public string Category { get; private set; } = string.Empty;
    public Money Price { get; private set; }
    public int Stock { get; private set; }
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow; // init: a repository can restore the stored date

    public abstract string Type { get; }             // children MUST implement
    public virtual bool TracksStock => true;         // children MAY override

    protected Product(Guid id, string name, string sku, string category, Money price, int stock) : base(id)
    {
        Sku = Required(sku, nameof(sku)).ToUpperInvariant(); // nameof survives renames
        UpdateDetails(name, category);
        Price = price;
        SetStock(stock);
        Raise(new ProductCreated(id, CreatedAtUtc));
    }

    public abstract Money CalculateShippingCost();

    public void UpdateDetails(string name, string category)
    {
        Name = Required(name, nameof(name));
        Category = Required(category, nameof(category));
    }

    public void ChangePrice(Money newPrice)
    {
        if (newPrice == Price) return;               // value equality from record struct
        Raise(new ProductPriceChanged(Id, Price, newPrice, DateTime.UtcNow));
        Price = newPrice;
    }

    public void SetStock(int quantity)
    {
        if (quantity < 0) throw new DomainException("Stock cannot be negative.");
        Stock = TracksStock ? quantity : 0;
    }

    private static string Required(string value, string field) =>
        string.IsNullOrWhiteSpace(value) ? throw new DomainException($"{field} is required.") : value.Trim();
}
