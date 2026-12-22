-- LEAST PRIVILEGE: each service gets its own login and may touch only its own schema.
-- Run with:  sqlcmd ... -v CatalogPwd="..." IdentityPwd="..." OrderingPwd="..." -i 10-security.sql
USE master;
GO
IF SUSER_ID(N'catalog_svc')  IS NULL CREATE LOGIN catalog_svc  WITH PASSWORD = N'$(CatalogPwd)';
IF SUSER_ID(N'identity_svc') IS NULL CREATE LOGIN identity_svc WITH PASSWORD = N'$(IdentityPwd)';
IF SUSER_ID(N'ordering_svc') IS NULL CREATE LOGIN ordering_svc WITH PASSWORD = N'$(OrderingPwd)';
GO
USE NovaMart;
GO
IF USER_ID(N'catalog_svc')  IS NULL CREATE USER catalog_svc  FOR LOGIN catalog_svc;
IF USER_ID(N'identity_svc') IS NULL CREATE USER identity_svc FOR LOGIN identity_svc;
IF USER_ID(N'ordering_svc') IS NULL CREATE USER ordering_svc FOR LOGIN ordering_svc;
GO
GRANT SELECT, INSERT, UPDATE, DELETE, EXECUTE ON SCHEMA::catalog    TO catalog_svc;
GRANT SELECT, INSERT, UPDATE, DELETE          ON SCHEMA::[identity] TO identity_svc;
GRANT SELECT, INSERT, UPDATE, DELETE, EXECUTE ON SCHEMA::ordering   TO ordering_svc;
GRANT EXECUTE ON TYPE::catalog.ProductImportType TO catalog_svc;
GO
