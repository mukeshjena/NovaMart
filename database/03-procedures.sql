USE NovaMart;
GO
IF TYPE_ID(N'catalog.ProductImportType') IS NULL
    CREATE TYPE catalog.ProductImportType AS TABLE
    (
        Id uniqueidentifier, Name nvarchar(200), Sku nvarchar(50),
        Category nvarchar(100), Price decimal(18,2), Stock int
    );
GO
-- Optional filters, safe sorting, paging and an OUTPUT parameter.
CREATE OR ALTER PROCEDURE catalog.usp_SearchProducts
    @Term nvarchar(200) = NULL, @CategoriesCsv nvarchar(max) = NULL,
    @MinPrice decimal(18,2) = NULL, @MaxPrice decimal(18,2) = NULL,
    @SortBy nvarchar(20) = N'name', @Descending bit = 0,
    @Page int = 1, @PageSize int = 10, @Total int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT @Total = COUNT(*)
    FROM catalog.Products
    WHERE IsDeleted = 0
      AND (@Term IS NULL OR Name LIKE N'%' + @Term + N'%')
      AND (@CategoriesCsv IS NULL OR Category IN (SELECT value FROM STRING_SPLIT(@CategoriesCsv, N',')))
      AND (@MinPrice IS NULL OR Price >= @MinPrice)
      AND (@MaxPrice IS NULL OR Price <= @MaxPrice)
    OPTION (RECOMPILE);   -- a fresh plan for each combination of filters (avoids parameter sniffing)

    SELECT Id, Name, Sku, Category, Price, Currency, Stock, ProductType, WeightKg, CreatedAtUtc
    FROM catalog.Products
    WHERE IsDeleted = 0
      AND (@Term IS NULL OR Name LIKE N'%' + @Term + N'%')
      AND (@CategoriesCsv IS NULL OR Category IN (SELECT value FROM STRING_SPLIT(@CategoriesCsv, N',')))
      AND (@MinPrice IS NULL OR Price >= @MinPrice)
      AND (@MaxPrice IS NULL OR Price <= @MaxPrice)
    ORDER BY
        CASE WHEN @SortBy = N'price' AND @Descending = 0 THEN Price END ASC,
        CASE WHEN @SortBy = N'price' AND @Descending = 1 THEN Price END DESC,
        CASE WHEN @SortBy = N'stock' AND @Descending = 0 THEN Stock END ASC,
        CASE WHEN @SortBy = N'stock' AND @Descending = 1 THEN Stock END DESC,
        CASE WHEN @SortBy = N'name'  AND @Descending = 1 THEN Name  END DESC,
        Name, Id
    OFFSET (@Page - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY
    OPTION (RECOMPILE);
END;
GO
-- TRY/CATCH + TRANSACTION: both inserts happen, or neither.
CREATE OR ALTER PROCEDURE catalog.usp_InsertProduct
    @Id uniqueidentifier, @Name nvarchar(200), @Sku nvarchar(50), @Category nvarchar(100),
    @Price decimal(18,2), @Currency char(3), @Stock int, @ProductType nvarchar(20), @WeightKg float = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;    -- any run-time error rolls the whole transaction back
    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM catalog.Categories WITH (UPDLOCK, HOLDLOCK) WHERE Name = @Category)
            INSERT INTO catalog.Categories (Name) VALUES (@Category);

        INSERT INTO catalog.Products
            (Id, Name, Sku, Category, Price, Currency, Stock, ProductType, WeightKg, CreatedAtUtc, IsDeleted)
        VALUES
            (@Id, @Name, @Sku, @Category, @Price, @Currency, @Stock, @ProductType, @WeightKg, SYSUTCDATETIME(), 0);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
        THROW;            -- re-raise the original error to the caller
    END CATCH
END;
GO
CREATE OR ALTER PROCEDURE catalog.usp_UpdateProduct
    @Id uniqueidentifier, @Name nvarchar(200), @Sku nvarchar(50), @Category nvarchar(100),
    @Price decimal(18,2), @Currency char(3), @Stock int, @ProductType nvarchar(20), @WeightKg float = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    IF NOT EXISTS (SELECT 1 FROM catalog.Categories WITH (UPDLOCK, HOLDLOCK) WHERE Name = @Category)
        INSERT INTO catalog.Categories (Name) VALUES (@Category);

    UPDATE catalog.Products
    SET Name = @Name, Category = @Category, Price = @Price, Currency = @Currency,
        Stock = @Stock, WeightKg = @WeightKg, UpdatedAtUtc = SYSUTCDATETIME()
    WHERE Id = @Id AND IsDeleted = 0;

    COMMIT TRANSACTION;
END;
GO
-- PESSIMISTIC LOCKING: UPDLOCK stops two sessions reading the same old stock and both writing.
CREATE OR ALTER PROCEDURE catalog.usp_AdjustStock
    @Id uniqueidentifier, @Delta int, @NewStock int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;

        SELECT @NewStock = Stock + @Delta
        FROM catalog.Products WITH (UPDLOCK, ROWLOCK)
        WHERE Id = @Id AND IsDeleted = 0;

        IF @NewStock IS NULL THROW 50001, N'Product not found.', 1;
        IF @NewStock < 0     THROW 50002, N'Not enough stock.', 1;

        UPDATE catalog.Products SET Stock = @NewStock WHERE Id = @Id;
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO
-- TABLE-VALUED PARAMETER + MERGE (insert new SKUs, update existing ones).
CREATE OR ALTER PROCEDURE catalog.usp_ImportProducts
    @Rows catalog.ProductImportType READONLY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @Actions TABLE (ActionName nvarchar(10));
    BEGIN TRANSACTION;

    INSERT INTO catalog.Categories (Name)
    SELECT DISTINCT r.Category FROM @Rows r
    WHERE NOT EXISTS (SELECT 1 FROM catalog.Categories c WHERE c.Name = r.Category);

    MERGE catalog.Products WITH (HOLDLOCK) AS target
    USING @Rows AS source
       ON target.Sku = source.Sku AND target.IsDeleted = 0
    WHEN MATCHED THEN
        UPDATE SET Name = source.Name, Category = source.Category, Price = source.Price,
                   Stock = source.Stock, UpdatedAtUtc = SYSUTCDATETIME()
    WHEN NOT MATCHED THEN
        INSERT (Id, Name, Sku, Category, Price, Currency, Stock, ProductType, WeightKg, CreatedAtUtc, IsDeleted)
        VALUES (source.Id, source.Name, source.Sku, source.Category, source.Price, 'INR', source.Stock,
                N'Physical', 1, SYSUTCDATETIME(), 0)
    OUTPUT $action INTO @Actions;   -- OUTPUT needs INTO because the table has a trigger

    COMMIT TRANSACTION;
    SELECT COUNT(*) FROM @Actions;
END;
GO
