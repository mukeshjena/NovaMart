USE NovaMart;
GO
-- CLUSTERED index = the table itself, sorted by key (here the primary key). Only one per table.
-- NONCLUSTERED index = a separate sorted copy of some columns.
-- INCLUDE makes it COVERING; WHERE makes it FILTERED.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Products_Category_Price')
    CREATE NONCLUSTERED INDEX IX_Products_Category_Price
        ON catalog.Products (Category, Price)
        INCLUDE (Name, Stock)
        WHERE IsDeleted = 0;
GO
INSERT INTO catalog.Categories (Name)
SELECT v.Name FROM (VALUES (N'Accessories'), (N'Books')) AS v(Name)
WHERE NOT EXISTS (SELECT 1 FROM catalog.Categories c WHERE c.Name = v.Name);

INSERT INTO catalog.Products (Id, Name, Sku, Category, Price, Currency, Stock, ProductType, WeightKg, CreatedAtUtc, IsDeleted)
SELECT v.Id, v.Name, v.Sku, v.Category, v.Price, 'INR', v.Stock, v.ProductType, v.WeightKg, SYSUTCDATETIME(), 0
FROM (VALUES
 (CAST('11111111-1111-1111-1111-111111111111' AS uniqueidentifier), N'Laptop Stand', N'LAP-STD', N'Accessories', 1499, 25, N'Physical', CAST(1.2 AS float)),
 (CAST('22222222-2222-2222-2222-222222222222' AS uniqueidentifier), N'Mechanical Keyboard', N'KEY-MEC', N'Accessories', 3999, 10, N'Physical', CAST(0.9 AS float)),
 (CAST('33333333-3333-3333-3333-333333333333' AS uniqueidentifier), N'C# Interview E-book', N'BOOK-CS', N'Books', 299, 0, N'Digital', NULL)
) AS v(Id, Name, Sku, Category, Price, Stock, ProductType, WeightKg)
WHERE NOT EXISTS (SELECT 1 FROM catalog.Products p WHERE p.Id = v.Id);
GO
