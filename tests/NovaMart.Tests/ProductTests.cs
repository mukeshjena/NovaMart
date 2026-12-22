using NovaMart.Catalog.Domain.Products;

namespace NovaMart.Tests;

// UNIT TESTS: one small piece, no database, no network. Pattern: Arrange, Act, Assert.
public sealed class ProductTests
{
    [Fact]
    public void Physical_product_charges_shipping_by_weight()
    {
        var product = new PhysicalProduct(Guid.NewGuid(), "Stand", "st-1", "Accessories", Money.Of(100), 5, 2.0);

        Assert.Equal(80m, product.CalculateShippingCost().Amount); // 40 + 20 * 2
    }

    [Fact]
    public void Digital_product_ships_free() // POLYMORPHISM: same call, different behaviour
    {
        Product product = new DigitalProduct(Guid.NewGuid(), "E-book", "bk-1", "Books", Money.Of(100));

        Assert.Equal(0m, product.CalculateShippingCost().Amount);
    }

    [Theory]                       // the same test with several inputs
    [InlineData(-1)]
    [InlineData(-100)]
    public void Negative_stock_is_rejected(int stock)
    {
        var product = new PhysicalProduct(Guid.NewGuid(), "Stand", "st-1", "Accessories", Money.Of(100), 5, 1);

        Assert.Throws<DomainException>(() => product.SetStock(stock));
    }
}
