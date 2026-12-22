USE NovaMart;
GO
IF OBJECT_ID(N'catalog.StockMovements') IS NULL
    CREATE TABLE catalog.StockMovements
    (
        Id           bigint IDENTITY(1,1) PRIMARY KEY,
        ProductId    uniqueidentifier NOT NULL REFERENCES catalog.Products(Id),
        OldStock     int NOT NULL,
        NewStock     int NOT NULL,
        ChangedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
        ChangedBy    sysname   NOT NULL DEFAULT SUSER_SNAME()
    );
GO
-- AFTER trigger. "inserted" holds new rows and "deleted" holds old rows.
-- Write it SET-BASED: one statement may change thousands of rows, and the trigger fires once.
CREATE OR ALTER TRIGGER catalog.trg_Products_StockAudit
ON catalog.Products
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO catalog.StockMovements (ProductId, OldStock, NewStock)
    SELECT d.Id, d.Stock, i.Stock
    FROM inserted AS i
    JOIN deleted  AS d ON d.Id = i.Id
    WHERE i.Stock <> d.Stock;
END;
GO
