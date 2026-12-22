-- NORMALISATION and QUERY PRACTICE. Run block by block and read each result.
USE NovaMart;
GO
DROP TABLE IF EXISTS lab.OrderFlat, lab.Lines, lab.Orders, lab.Items, lab.Customers;
-- Not normalised: repeating groups and repeated facts.
CREATE TABLE lab.OrderFlat (OrderId int, CustomerName nvarchar(50), CustomerCity nvarchar(50), Items nvarchar(200));
INSERT INTO lab.OrderFlat VALUES (1, N'Asha', N'Pune', N'Pen:10,Book:200'), (2, N'Asha', N'Pune', N'Book:200');
-- 1NF: one value per cell, one row per item (see Lines). 2NF: nothing depends on only part of a key
-- (item price moves to Items). 3NF: nothing depends on a non-key column (city moves to Customers).
CREATE TABLE lab.Customers (Id int PRIMARY KEY, Name nvarchar(50) NOT NULL, City nvarchar(50) NOT NULL);
CREATE TABLE lab.Items (Id int PRIMARY KEY, Name nvarchar(50) NOT NULL UNIQUE, Price decimal(10,2) NOT NULL);
CREATE TABLE lab.Orders (Id int PRIMARY KEY, CustomerId int NOT NULL REFERENCES lab.Customers(Id));
CREATE TABLE lab.Lines (OrderId int REFERENCES lab.Orders(Id), ItemId int REFERENCES lab.Items(Id),
                        Qty int NOT NULL, PRIMARY KEY (OrderId, ItemId));   -- composite key
INSERT INTO lab.Customers VALUES (1, N'Asha', N'Pune'), (2, N'Ravi', N'Delhi');
INSERT INTO lab.Items VALUES (1, N'Pen', 10), (2, N'Book', 200), (3, N'Bag', 900);
INSERT INTO lab.Orders VALUES (1, 1), (2, 1);
INSERT INTO lab.Lines VALUES (1, 1, 2), (1, 2, 1), (2, 2, 3);
GO
-- JOINs: INNER = matches only, LEFT = all from the left (Ravi has no orders).
SELECT c.Name, o.Id AS OrderId FROM lab.Customers c INNER JOIN lab.Orders o ON o.CustomerId = c.Id;
SELECT c.Name, o.Id AS OrderId FROM lab.Customers c LEFT JOIN lab.Orders o ON o.CustomerId = c.Id;
-- GROUP BY + HAVING (WHERE filters rows, HAVING filters groups).
SELECT o.CustomerId, SUM(l.Qty * i.Price) AS Total
FROM lab.Orders o JOIN lab.Lines l ON l.OrderId = o.Id JOIN lab.Items i ON i.Id = l.ItemId
GROUP BY o.CustomerId HAVING SUM(l.Qty * i.Price) > 100;
-- EXISTS / NOT EXISTS
SELECT Name FROM lab.Customers c WHERE NOT EXISTS (SELECT 1 FROM lab.Orders o WHERE o.CustomerId = c.Id);
-- CTE + window functions
WITH Ranked AS
(
    SELECT Name, Price,
           ROW_NUMBER() OVER (ORDER BY Price DESC) AS RowNo,
           RANK()       OVER (ORDER BY Price DESC) AS Rnk,
           DENSE_RANK() OVER (ORDER BY Price DESC) AS DenseRnk,
           LAG(Price)   OVER (ORDER BY Price DESC) AS PreviousPrice,
           SUM(Price)   OVER (ORDER BY Price DESC ROWS UNBOUNDED PRECEDING) AS RunningTotal
    FROM lab.Items
)
SELECT * FROM Ranked;   -- add WHERE DenseRnk = 2 for the second highest price
-- Recursive CTE
WITH Numbers AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM Numbers WHERE n < 10) SELECT n FROM Numbers;
-- Delete duplicates, keeping one.
WITH Dups AS (SELECT ROW_NUMBER() OVER (PARTITION BY CustomerName, CustomerCity ORDER BY OrderId) AS rn FROM lab.OrderFlat)
DELETE FROM Dups WHERE rn > 1;
-- Temp table (tempdb, has statistics) vs table variable (small row counts).
CREATE TABLE #big (Id int); DECLARE @small TABLE (Id int); DROP TABLE #big;
-- Dynamic SQL done safely: the value is a parameter, never concatenated.
EXEC sp_executesql N'SELECT * FROM lab.Items WHERE Name = @n', N'@n nvarchar(50)', @n = N'Pen';
GO
-- TEMPORAL TABLE: SQL Server keeps every old version for you.
IF OBJECT_ID(N'lab.Prices') IS NULL
    CREATE TABLE lab.Prices
    (
        Id int PRIMARY KEY, Price decimal(10,2) NOT NULL,
        ValidFrom datetime2 GENERATED ALWAYS AS ROW START,
        ValidTo   datetime2 GENERATED ALWAYS AS ROW END,
        PERIOD FOR SYSTEM_TIME (ValidFrom, ValidTo)
    ) WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = lab.PricesHistory));
GO
DELETE FROM lab.Prices;
INSERT INTO lab.Prices (Id, Price) VALUES (1, 10);
UPDATE lab.Prices SET Price = 12 WHERE Id = 1;
SELECT * FROM lab.Prices FOR SYSTEM_TIME ALL;
GO
-- PARTITIONING: one logical table split by year.
IF NOT EXISTS (SELECT 1 FROM sys.partition_functions WHERE name = N'pf_Year')
BEGIN
    CREATE PARTITION FUNCTION pf_Year (date) AS RANGE RIGHT FOR VALUES ('2025-01-01', '2026-01-01', '2027-01-01');
    CREATE PARTITION SCHEME ps_Year AS PARTITION pf_Year ALL TO ([PRIMARY]);
    CREATE TABLE lab.Sales (SaleDate date NOT NULL, Amount decimal(10,2) NOT NULL) ON ps_Year (SaleDate);
END;
INSERT INTO lab.Sales VALUES ('2025-06-01', 10), ('2026-06-01', 20);
SELECT $PARTITION.pf_Year(SaleDate) AS PartitionNo, * FROM lab.Sales;
GO
-- BACKUP
BACKUP DATABASE NovaMart TO DISK = N'/var/opt/mssql/data/NovaMart.bak' WITH INIT;
GO
