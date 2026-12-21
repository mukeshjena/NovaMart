@echo off
docker exec novamart-sql bash -c "/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P \"$MSSQL_SA_PASSWORD\" -C -I -b -i /scripts/%1"