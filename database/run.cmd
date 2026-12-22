@echo off
REM Usage: database\run.cmd 01-views.sql   (runs a script inside the SQL Server container)
docker exec novamartfull-sql bash -c "/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P \"$MSSQL_SA_PASSWORD\" -C -I -b -i /scripts/%1"
