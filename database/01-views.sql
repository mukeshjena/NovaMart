USE NovaMart;
GO
-- VIEW: a saved SELECT. It hides columns and repeated logic; it stores no data.
CREATE OR ALTER VIEW catalog.vw_ProductSummary
AS
SELECT Id, Name, Sku, Category, Price, Stock, ProductType,
       CASE WHEN ProductType = N'Digital' THEN N'Always available'
            WHEN Stock = 0 THEN N'Out of stock'
            WHEN Stock < 10 THEN N'Low'
            ELSE N'In stock' END AS StockStatus
FROM catalog.Products
WHERE IsDeleted = 0;
GO
-- INDEXED VIEW: SCHEMABINDING + a unique clustered index makes SQL Server STORE the result.
CREATE OR ALTER VIEW catalog.vw_CategoryStock
WITH SCHEMABINDING
AS
SELECT Category,
       COUNT_BIG(*)       AS ProductCount,   -- required in indexed views with GROUP BY
       SUM(Stock)         AS TotalStock,
       SUM(Price * Stock) AS StockValue
FROM catalog.Products
WHERE IsDeleted = 0
GROUP BY Category;
GO
CREATE UNIQUE CLUSTERED INDEX IX_vw_CategoryStock ON catalog.vw_CategoryStock (Category);
GO
