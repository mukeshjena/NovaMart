-- ARCHIVING: move old orders out of the busy tables, in small batches so locks stay short.
-- Run after the Ordering migration.
USE NovaMart;
GO
IF OBJECT_ID(N'archive.Orders') IS NULL
    CREATE TABLE archive.Orders
    (
        Id uniqueidentifier PRIMARY KEY, UserId uniqueidentifier NOT NULL, Email nvarchar(256) NOT NULL,
        Status nvarchar(20) NOT NULL, Total decimal(18,2) NOT NULL, CreatedAtUtc datetime2 NOT NULL,
        ArchivedAtUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
IF OBJECT_ID(N'archive.OrderItems') IS NULL
    CREATE TABLE archive.OrderItems
    (
        Id bigint PRIMARY KEY, OrderId uniqueidentifier NOT NULL REFERENCES archive.Orders(Id),
        ProductId uniqueidentifier NOT NULL, ProductName nvarchar(200) NOT NULL,
        UnitPrice decimal(18,2) NOT NULL, Quantity int NOT NULL
    );
GO
CREATE OR ALTER PROCEDURE archive.usp_ArchiveOrders
    @OlderThanDays int = 90, @BatchSize int = 500, @Moved int = 0 OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Cutoff datetime2 = DATEADD(DAY, -@OlderThanDays, SYSUTCDATETIME());
    DECLARE @Ids TABLE (Id uniqueidentifier PRIMARY KEY);
    SET @Moved = 0;

    WHILE 1 = 1
    BEGIN
        DELETE FROM @Ids;
        BEGIN TRANSACTION;

        -- READPAST skips rows that others have locked instead of waiting for them.
        INSERT INTO @Ids
        SELECT TOP (@BatchSize) Id FROM ordering.Orders WITH (UPDLOCK, READPAST) WHERE CreatedAtUtc < @Cutoff;

        IF @@ROWCOUNT = 0
        BEGIN
            COMMIT TRANSACTION;
            BREAK;
        END;

        INSERT INTO archive.Orders (Id, UserId, Email, Status, Total, CreatedAtUtc)
        SELECT o.Id, o.UserId, o.Email, o.Status, o.Total, o.CreatedAtUtc
        FROM ordering.Orders o JOIN @Ids i ON i.Id = o.Id;

        INSERT INTO archive.OrderItems (Id, OrderId, ProductId, ProductName, UnitPrice, Quantity)
        SELECT oi.Id, oi.OrderId, oi.ProductId, oi.ProductName, oi.UnitPrice, oi.Quantity
        FROM ordering.OrderItems oi JOIN @Ids i ON i.Id = oi.OrderId;

        DELETE o FROM ordering.Orders o JOIN @Ids i ON i.Id = o.Id;   -- items go by cascade

        SET @Moved += (SELECT COUNT(*) FROM @Ids);
        COMMIT TRANSACTION;
    END;
END;
GO
IF USER_ID(N'ordering_svc') IS NOT NULL GRANT SELECT, INSERT, EXECUTE ON SCHEMA::archive TO ordering_svc;
GO
-- Try:  DECLARE @n int; EXEC archive.usp_ArchiveOrders @OlderThanDays = 0, @Moved = @n OUTPUT; SELECT @n;
