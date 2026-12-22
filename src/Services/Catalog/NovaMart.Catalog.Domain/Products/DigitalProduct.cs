namespace NovaMart.Catalog.Domain.Products;

// SOLID - LSP (Liskov Substitution): code that works with Product works with this child too.
// Stock calls do not crash; a digital product simply always reports zero stock.
public sealed class DigitalProduct(Guid id, string name, string sku, string category, Money price)
    : Product(id, name, sku, category, price, stock: 0)   // named argument
{
    public override string Type => "Digital";
    public override bool TracksStock => false;
    public override Money CalculateShippingCost() => Money.Of(0, Price.Currency);
}
