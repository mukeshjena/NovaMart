-- One database, one SCHEMA per microservice. Tables are addressed as schema.table.
IF DB_ID(N'NovaMart') IS NULL CREATE DATABASE NovaMart;
GO
-- READ_COMMITTED_SNAPSHOT: readers see the last committed version instead of waiting for writers.
ALTER DATABASE NovaMart SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
GO
USE NovaMart;
GO
IF SCHEMA_ID(N'catalog')  IS NULL EXEC(N'CREATE SCHEMA catalog');
IF SCHEMA_ID(N'identity') IS NULL EXEC(N'CREATE SCHEMA [identity]'); -- reserved word, so use brackets
IF SCHEMA_ID(N'ordering') IS NULL EXEC(N'CREATE SCHEMA ordering');
IF SCHEMA_ID(N'archive')  IS NULL EXEC(N'CREATE SCHEMA archive');
IF SCHEMA_ID(N'lab')      IS NULL EXEC(N'CREATE SCHEMA lab');
GO
