namespace NovaMart.Catalog.Domain.Products;

// SOLID - OCP (Open/Closed): a new kind of product is a new class; Product itself is not edited.
public sealed class PhysicalProduct(Guid id, string name, string sku, string category, Money price, int stock, double weightKg)
    : Product(id, name, sku, category, price, stock)
{
    public double WeightKg { get; } = weightKg > 0 ? weightKg : throw new DomainException("Weight must be positive.");

    public override string Type => "Physical";

    // EXPLICIT CASTING: double to decimal is never automatic in C#.
    public override Money CalculateShippingCost() => Money.Of(40m + (decimal)WeightKg * 20m, Price.Currency);
}
