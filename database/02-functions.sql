USE NovaMart;
GO
-- SCALAR FUNCTION: returns one value.
CREATE OR ALTER FUNCTION catalog.fn_ShippingCost (@ProductType nvarchar(20), @WeightKg float)
RETURNS decimal(18,2)
AS
BEGIN
    RETURN CASE WHEN @ProductType = N'Physical'
                THEN CAST(40 + ISNULL(@WeightKg, 0) * 20 AS decimal(18,2))
                ELSE 0 END;
END;
GO
-- INLINE TABLE-VALUED FUNCTION: a view that takes parameters. Usually faster than multi-statement ones.
CREATE OR ALTER FUNCTION catalog.tvf_ProductsByCategory (@Category nvarchar(100))
RETURNS TABLE
AS
RETURN
(
    SELECT Id, Name, Price, Stock, catalog.fn_ShippingCost(ProductType, WeightKg) AS ShippingCost
    FROM catalog.Products
    WHERE Category = @Category AND IsDeleted = 0
);
GO
-- Try: SELECT * FROM catalog.tvf_ProductsByCategory(N'Accessories');
