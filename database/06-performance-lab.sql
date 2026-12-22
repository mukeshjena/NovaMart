-- QUERY OPTIMISATION LAB. Open in SSMS, press Ctrl+M (actual execution plan) and run ONE block at a time.
USE NovaMart;
GO
IF OBJECT_ID(N'catalog.ProductsPerf') IS NULL
    CREATE TABLE catalog.ProductsPerf
    (
        Id        int IDENTITY(1,1) CONSTRAINT PK_ProductsPerf PRIMARY KEY CLUSTERED,
        Sku       nvarchar(50)  NOT NULL,
        Name      nvarchar(200) NOT NULL,
        Category  nvarchar(100) NOT NULL,
        Price     decimal(18,2) NOT NULL,
        CreatedAt datetime2     NOT NULL
    );
GO
-- 1 million rows in one set-based statement (no loop).
IF NOT EXISTS (SELECT 1 FROM catalog.ProductsPerf)
    INSERT INTO catalog.ProductsPerf (Sku, Name, Category, Price, CreatedAt)
    SELECT TOP (1000000)
        CONCAT(N'SKU-', n), CONCAT(N'Item ', n), CONCAT(N'Cat', n % 50), n % 9000,
        DATEADD(MINUTE, -(n % 1000000), SYSUTCDATETIME())
    FROM (SELECT ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
          FROM sys.all_objects a CROSS JOIN sys.all_objects b) AS numbers;
GO
SET STATISTICS IO, TIME ON;
GO
-- Start without the lab indexes, so the script can be run again.
DROP INDEX IF EXISTS IX_Perf_Sku ON catalog.ProductsPerf;
DROP INDEX IF EXISTS IX_Perf_CreatedAt ON catalog.ProductsPerf;
GO
-- A) Before: clustered index SCAN. Note "logical reads".
SELECT Id, Name, Price FROM catalog.ProductsPerf WHERE Sku = N'SKU-500000';
GO
CREATE NONCLUSTERED INDEX IX_Perf_Sku ON catalog.ProductsPerf (Sku);
GO
-- After: index SEEK plus a KEY LOOKUP for Name and Price.
SELECT Id, Name, Price FROM catalog.ProductsPerf WHERE Sku = N'SKU-500000';
GO
CREATE NONCLUSTERED INDEX IX_Perf_Sku ON catalog.ProductsPerf (Sku) INCLUDE (Name, Price) WITH (DROP_EXISTING = ON);
GO
-- Covering index: the key lookup is gone.
SELECT Id, Name, Price FROM catalog.ProductsPerf WHERE Sku = N'SKU-500000';
GO
CREATE NONCLUSTERED INDEX IX_Perf_CreatedAt ON catalog.ProductsPerf (CreatedAt);
GO
-- B) NOT SARGable: a function on the column forces a scan.
SELECT COUNT(*) FROM catalog.ProductsPerf WHERE YEAR(CreatedAt) = YEAR(SYSUTCDATETIME());
-- SARGable: compare the bare column with a range, so the index can seek.
SELECT COUNT(*) FROM catalog.ProductsPerf
WHERE CreatedAt >= DATEFROMPARTS(YEAR(SYSUTCDATETIME()), 1, 1)
  AND CreatedAt <  DATEFROMPARTS(YEAR(SYSUTCDATETIME()) + 1, 1, 1);
GO
-- C) OFFSET paging reads and throws away 900,000 rows. KEYSET paging jumps straight there.
SELECT Id, Name FROM catalog.ProductsPerf ORDER BY Id OFFSET 900000 ROWS FETCH NEXT 20 ROWS ONLY;
SELECT TOP (20) Id, Name FROM catalog.ProductsPerf WHERE Id > 900000 ORDER BY Id;
GO
-- D) Index health and missing-index hints.
SELECT OBJECT_NAME(s.object_id) AS TableName, i.name, s.user_seeks, s.user_scans, s.user_lookups, s.user_updates
FROM sys.dm_db_index_usage_stats s JOIN sys.indexes i ON i.object_id = s.object_id AND i.index_id = s.index_id
WHERE s.database_id = DB_ID();
SELECT equality_columns, inequality_columns, included_columns, statement FROM sys.dm_db_missing_index_details;
UPDATE STATISTICS catalog.ProductsPerf;
GO
