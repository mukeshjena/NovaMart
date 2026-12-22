# NovaMart - complete project

## 1. Before you start (once)
- Docker Desktop running, with at least 8 GB memory for it (SQL Server and Kafka are heavy).
- .NET 11 SDK (`dotnet --list-sdks` shows 11.x).
- For Kubernetes: Docker Desktop > Settings > Kubernetes > Enable, cluster type **kubeadm**.
- Internet access for the first run (images and NuGet/npm packages).

Extract the zip so the folder is `C:\Projects\NovaMart-complete` (no spaces or `&` in the path).
It is a separate copy. Your own practice project and its database are not changed; its running
containers are only stopped, because both use the same ports.

## 2. Run with Docker (one command)
```
cd /d C:\Projects\NovaMart-complete
setup-docker.cmd
smoke-test.cmd
```
`setup-docker.cmd` creates `deploy\.env` with random passwords, starts SQL Server, creates the EF Core
migrations and all database objects, then builds and starts every container.

| What | Address |
|---|---|
| Gateway (API) | http://localhost:5000/api/products |
| Angular | http://localhost:4201 |
| React | http://localhost:5174 |
| RabbitMQ (user `novamart`) | http://localhost:15672 |
| Catalog, GraphQL | http://localhost:5080/graphql |

The admin login (`ADMIN_EMAIL`, `ADMIN_PASSWORD`) and all other passwords are in `deploy\.env`.

Daily use:
```
docker compose -f deploy/compose.yml up -d
docker compose -f deploy/compose.yml ps
docker compose -f deploy/compose.yml logs -f notification
docker compose -f deploy/compose.yml down
```

## 3. Run with Kubernetes (one command)
```
setup-k8s.cmd
k8s-open.cmd
smoke-test.cmd
```
`setup-k8s.cmd` builds the images, stops Docker Compose, creates the namespace and secret, deploys
everything, creates the database inside the cluster and restarts the apps. `k8s-open.cmd` opens
port-forward windows, so the addresses are the same as above (without port 5080).

Daily use:
```
kubectl -n novamart get pods
kubectl -n novamart logs deployment/catalog
kubectl -n novamart describe pod sqlserver-0
kubectl -n novamart scale deployment/catalog --replicas=3
kubectl -n novamart rollout undo deployment/catalog
```
Remove it from the cluster (this also deletes the cluster database):
```
kubectl delete namespace novamart
```

## 4. The same steps by hand (to learn them)
Use this instead of the scripts. All commands are for cmd, from the project folder.

### Docker
```
copy deploy\.env.example deploy\.env
notepad deploy\.env
```
Fill every value: letters and digits only, SQL password with upper, lower and digit (8+),
JWT_KEY 32+ characters. Then:
```
docker compose -f deploy/compose.yml up -d --wait sqlserver
dotnet tool update --global dotnet-ef
database\run.cmd 00-create-database.sql

set "ConnectionStrings__NovaMart=Server=localhost,14333;Database=NovaMart;User Id=sa;Password=YOUR_PASSWORD;TrustServerCertificate=True"
set "Jwt__Key=design-time-only-value-never-used-at-runtime-000"
set CATI=src\Services\Catalog\NovaMart.Catalog.Infrastructure
set CATA=src\Services\Catalog\NovaMart.Catalog.Api
set ID=src\Services\Identity\NovaMart.Identity.Api
set ORD=src\Services\Ordering\NovaMart.Ordering.Api
```
Run the three `migrations add` lines only if the `Migrations` folders do not exist yet:
```
dotnet ef migrations add InitialCatalog -p %CATI% -s %CATA% -o Persistence/Migrations
dotnet ef migrations add InitialIdentity -p %ID% -o Data/Migrations
dotnet ef migrations add InitialOrdering -p %ORD% -o Data/Migrations

dotnet ef database update -p %CATI% -s %CATA%
dotnet ef database update -p %ID%
dotnet ef database update -p %ORD%

database\run.cmd 01-views.sql
database\run.cmd 02-functions.sql
database\run.cmd 03-procedures.sql
database\run.cmd 04-triggers.sql
database\run.cmd 05-indexes-and-seed.sql
database\run.cmd 09-archive.sql

docker compose -f deploy/compose.yml up -d --build
```

### Kubernetes
Do the Docker steps once first (they create the migrations), then:
```
docker compose -f deploy/compose.yml build
docker compose -f deploy/compose.yml down
copy deploy\secrets.env.example deploy\secrets.env
notepad deploy\secrets.env
kubectl config use-context docker-desktop
kubectl apply -f deploy/k8s/00-namespace-config.yml
kubectl -n novamart create secret generic novamart-secrets --from-env-file=deploy/secrets.env
kubectl apply -f deploy/k8s
kubectl -n novamart get pods -w
```
When `sqlserver-0` is Running (press Ctrl+C to stop watching):
```
kubectl -n novamart cp database sqlserver-0:/tmp/nmdb
kubectl -n novamart exec sqlserver-0 -- bash -c "/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $MSSQL_SA_PASSWORD -C -I -b -i /tmp/nmdb/00-create-database.sql"
```
In a second window:
```
kubectl -n novamart port-forward svc/sqlserver 14334:1433
```
Back in the first window, set the variables again with port **14334** and the password from
`secrets.env`, run the three `dotnet ef database update` commands, then:
```
for %f in (01-views 02-functions 03-procedures 04-triggers 05-indexes-and-seed 09-archive) do kubectl -n novamart exec sqlserver-0 -- bash -c "/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $MSSQL_SA_PASSWORD -C -I -b -i /tmp/nmdb/%f.sql"
kubectl -n novamart rollout restart deployment catalog identity ordering notification gateway
```

## 5. Optional extras
Traces and metrics (Docker):
```
docker compose -f deploy/compose.yml --profile observability up -d
```
Aspire http://localhost:18888, Prometheus http://localhost:9090, Grafana http://localhost:3000.
The dashboard asks for a token: see `docker compose -f deploy/compose.yml logs aspire`.

Ingress and autoscaling (Kubernetes):
```
winget install Helm.Helm
helm repo add traefik https://traefik.github.io/charts
helm repo update
helm install traefik traefik/traefik -n traefik --create-namespace
curl -H "Host: novamart.localhost" http://localhost/api/products
kubectl apply -f https://github.com/kubernetes-sigs/metrics-server/releases/latest/download/components.yaml
kubectl -n kube-system patch deployment metrics-server --type=json -p "[{\"op\":\"add\",\"path\":\"/spec/template/spec/containers/0/args/-\",\"value\":\"--kubelet-insecure-tls\"}]"
kubectl -n novamart get hpa
```

Tests and C# practice:
```
dotnet test
dotnet run --project labs\NovaMart.CSharpLab
```

## 6. Problems
| Symptom | Fix |
|---|---|
| SQL Server stays unhealthy after you changed or deleted `deploy\.env` | The old data volume has the old password. `docker compose -f deploy/compose.yml down -v` deletes this copy's database, then run setup again. |
| Port is already allocated | Something else uses it: `netstat -ano \| findstr :5000` |
| Pods show `ImagePullBackOff` for `novamart/...` | Kubernetes type must be kubeadm, and the images must be built. |
| A pod restarts again and again | `kubectl -n novamart logs <pod> --previous` |
| Build error during setup | Send the first `error` lines of the output. |
