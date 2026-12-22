-- TRANSACTIONS LAB. Needs TWO query windows (A and B) in SSMS. Run line groups in the order shown.
USE NovaMart;
GO
IF OBJECT_ID(N'lab.Accounts') IS NULL
BEGIN
    CREATE TABLE lab.Accounts (Id int PRIMARY KEY, Balance decimal(18,2) NOT NULL CHECK (Balance >= 0));
    INSERT INTO lab.Accounts VALUES (1, 1000), (2, 1000);
END;
GO
-- 1) ATOMICITY: the CHECK fails on the second update, so the first is rolled back too.
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRAN;
    UPDATE lab.Accounts SET Balance += 5000 WHERE Id = 2;
    UPDATE lab.Accounts SET Balance -= 5000 WHERE Id = 1;
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK;
    SELECT ERROR_NUMBER() AS Number, ERROR_MESSAGE() AS Message, ERROR_LINE() AS Line;
END CATCH;
SELECT * FROM lab.Accounts;
GO
-- 2) SAVEPOINT: undo only part of a transaction.
BEGIN TRAN;
UPDATE lab.Accounts SET Balance += 10 WHERE Id = 1;
SAVE TRAN BeforeSecond;
UPDATE lab.Accounts SET Balance += 10 WHERE Id = 2;
ROLLBACK TRAN BeforeSecond;
COMMIT;
GO
-- 3) DIRTY READ. A:  BEGIN TRAN; UPDATE lab.Accounts SET Balance = 1 WHERE Id = 1;
--                B:  SELECT * FROM lab.Accounts WITH (NOLOCK);   -- sees 1, which is not committed
--                A:  ROLLBACK;
-- Isolation levels, weakest first: READ UNCOMMITTED (dirty reads), READ COMMITTED (default),
-- REPEATABLE READ (rows you read cannot change), SERIALIZABLE (no new "phantom" rows),
-- SNAPSHOT (reads a consistent old version, no shared locks).
-- 4) DEADLOCK. A step 1:  BEGIN TRAN; UPDATE lab.Accounts SET Balance += 1 WHERE Id = 1;
--              B step 1:  BEGIN TRAN; UPDATE lab.Accounts SET Balance += 1 WHERE Id = 2;
--              A step 2:  UPDATE lab.Accounts SET Balance += 1 WHERE Id = 2;   -- waits
--              B step 2:  UPDATE lab.Accounts SET Balance += 1 WHERE Id = 1;   -- error 1205 in one window
-- Fixes: update tables and rows in the SAME ORDER everywhere, keep transactions short,
-- index the WHERE columns, and retry error 1205 in the application.
-- 5) Who is blocking whom?
SELECT session_id, blocking_session_id, wait_type, wait_time FROM sys.dm_exec_requests WHERE blocking_session_id <> 0;
