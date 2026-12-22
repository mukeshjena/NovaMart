# NovaMart setup notes

## Stage 1: Check the tools

**What and why:** confirm every tool exists before building, so later errors are about the code and not the laptop.

| Command (PowerShell) | What it does | Result on 2026-12-22 |
|---|---|---|
| `dotnet --list-sdks` | Lists installed .NET SDKs | 11.0.101 (`global.json` asks for 11.0.100 or a later feature band) |
| `docker version` / `docker compose version` | Client and server (engine) versions | 28.3.3 / Compose 2.39.2 |
| `docker info --format '{{.NCPU}} {{.MemTotal}}'` | CPU and memory Docker can use | 8 CPUs, about 7.7 GiB (laptop has 15.8 GB) |
| `kubectl version --client` | Kubernetes command line tool | 1.32.2 |
| `kubectl config get-contexts` | Which cluster kubectl talks to | `docker-desktop` |
| `kubectl get nodes` | Is the cluster running | 1 node, Ready, v1.32.2 |
| `git --version` | Source control | 2.45.1 |
| `gh auth status` | GitHub command line and login | 2.80.0, logged in |
| `node --version` / `npm --version` | For the Angular and React apps | 26.13.0 / 12.0.2 |
| `dotnet ef --version` | Entity Framework tool | 11.0.1 |

**Watch out:** Docker has slightly less than the 8 GB the README asks for. SQL Server and Kafka are heavy, so stop Docker Compose before starting Kubernetes.

**Interview question:** What is the difference between the .NET SDK and the .NET runtime?

**Answer:** The runtime only runs an application. The SDK includes the runtime plus the compiler and tools to build, test and publish it. A production container usually has only the runtime, so the image is smaller and has less to attack.

## Stage 2: Tour of the solution

**What and why:** know where everything lives, so you can explain the design in an interview.

**Commands (from the project folder):**

| Command | What it does |
|---|---|
| `dotnet sln NovaMart.slnx list` | Lists the projects in the solution |
| `dotnet list <project.csproj> reference` | Shows which projects one project depends on |
| `dotnet list <project.csproj> package` | Shows its NuGet packages |

### Projects

| Project | Job |
|---|---|
| NovaMart.SharedKernel | Base building blocks: Entity, AggregateRoot, Result, repository and CQRS interfaces, Dispatcher |
| NovaMart.Contracts | Messages shared between services: integration events and `stock.proto` (gRPC) |
| NovaMart.ServiceDefaults | Setup shared by the web services: JWT, cache, health checks, middleware, filters |
| NovaMart.Catalog.Domain | Product rules. No database or web code |
| NovaMart.Catalog.Application | Use cases (commands and queries), validation, caching |
| NovaMart.Catalog.Infrastructure | EF Core, ADO.NET and in-memory repositories |
| NovaMart.Catalog.Api | REST, GraphQL, gRPC server, SignalR |
| NovaMart.Identity.Api | Login and JWT tokens (minimal APIs) |
| NovaMart.Ordering.Api | Orders, saga, outbox, RabbitMQ and Kafka publishing |
| NovaMart.Notification.Worker | Background consumer of order messages, calls a webhook |
| NovaMart.Gateway | YARP: routing, load balancing, rate limiting, CORS |
| NovaMart.Tests | Unit and API tests for Catalog |
| NovaMart.CSharpLab | Small C# practice program |

### Clean Architecture (only Catalog uses all four layers)
`Catalog.Api -> Infrastructure -> Application -> Domain -> SharedKernel`

Dependencies point inwards. Domain knows nothing about SQL or HTTP. Identity, Ordering and Notification are one project each because they are smaller.

### SOLID
| Letter | Meaning | File |
|---|---|---|
| S | One class, one job | `Catalog.Application/Products/CreateProduct.cs` |
| O | Add a class instead of editing one | `Catalog.Domain/Products/PhysicalProduct.cs` |
| L | A child works wherever the parent works | `Catalog.Domain/Products/DigitalProduct.cs` |
| I | Small interfaces | `SharedKernel/IRepository.cs` (`IReadRepository`, `IRepository`) |
| D | Depend on interfaces, inner layer owns them | `Catalog.Domain/Products/IProductRepository.cs` |

### Design patterns
| Pattern | File | In one line |
|---|---|---|
| CQRS | `SharedKernel/Messaging/Contracts.cs` | Commands change data, queries only read |
| Mediator | `SharedKernel/Messaging/Dispatcher.cs` | Controller sends a request, the dispatcher finds the handler |
| Decorator / pipeline | `Catalog.Application/Behaviors/` | Logging, validation and caching wrap each handler |
| Repository | `Catalog.Infrastructure/Persistence/` | Business code does not know how data is stored |
| Strategy | `Catalog.Infrastructure/DependencyInjection.cs` | Config picks EfCore, AdoNet or InMemory (we use EfCore) |
| Factory | `Catalog.Domain/Products/Money.cs`, `CreateProduct.cs` | One controlled way to create objects |
| Value object | `Money.cs` | Compared by value, cannot be negative |
| Result | `SharedKernel/Result.cs` | Expected errors are returned, not thrown |
| Cache-aside | `Behaviors/CachingBehavior.cs` | Read cache first, else load and store |
| Saga | `Ordering.Api/Services/OrderService.cs` | Undo reserved stock if a later step fails |
| Outbox | `Ordering.Api/Messaging/OutboxPublisher.cs` | Save the message with the order, publish it later |
| API gateway | `Gateway/Program.cs` | One public entry point |

**Interview question:** Why does the repository interface live in Domain and not in Infrastructure?

**Answer:** So that business code does not depend on the database. The inner layer says what it needs, the outer layer implements it. This is Dependency Inversion, and it lets us test with an in-memory repository.

## Stages 3 to 13: full run on 2026-12-22

Run it yourself from PowerShell: `.\scripts\watch-all.ps1` (resume with `-From 8`).
Stage 0 of the script deletes the NovaMart containers, images, Kubernetes namespace and the `novamartfull` database volume.

### Stage 3: Git safety
`git check-ignore -v deploy/.env` shows the ignore rule; `git ls-files` shows no secret file is tracked.
**Q:** How do you keep secrets out of git? **A:** `.gitignore` locally, a secret store in real environments. If one is pushed, change it.

### Stage 4: Build and test
`dotnet build NovaMart.slnx`, then `dotnet test`. Result: 10 of 10 tests passed.
Two build errors were fixed: a missing package in the Notification worker (`Microsoft.Extensions.Caching.Memory`) and an ambiguous `Error` type in `ResultExtensions.cs`.
**Q:** Unit vs integration test? **A:** A unit test checks one class alone; an integration test runs parts together.

### Stage 5: Migrations
`dotnet ef migrations has-pending-model-changes` passed for Catalog, Identity and Ordering.
The older Catalog migrations (InitialCatalog, NormalizeCategories) were replaced by one new InitialCatalog. The old files are in git history at commit `ea1a59a`.
**Q:** What is a migration? **A:** Versioned code that moves the database schema to match the model.

### Stage 6: Docker Compose
`.\setup-docker.cmd`: check Docker, read `deploy\.env`, start SQL Server, create the database, build and start all containers.
**Q:** Why a multi-stage build? **A:** Build with the large SDK image, ship only the small runtime image.

### Stage 7: Database
Listed schemas, tables, views, procedures, triggers and indexes, then ran labs 06, 07, 08 and 10.

| Lab | What happened | Lesson |
|---|---|---|
| 06 performance | Search by SKU: 13,004 logical reads with no index, 6 with an index, 3 with a covering index | An index avoids reading the whole table; INCLUDE avoids the extra lookup |
| 06 performance | Paging at row 900,000: 11,536 reads with OFFSET, 4 with keyset | Keyset paging stays fast on any page |
| 07 transactions | Error 547 (CHECK constraint); both balances stayed 1000 | Atomicity: all or nothing |
| 08 queries | INNER JOIN returns 2 rows, LEFT JOIN 3 (Ravi has no order); window functions add ranks and running totals | Know the join types |
| 10 security | One login per service, limited to its own schema | Least privilege |

**Q:** View vs stored procedure? **A:** A view is a saved SELECT; a procedure takes parameters and can change data.

### Stage 8: Proof that each part works
| Part | Proof |
|---|---|
| JWT and session revoke | Token worked (200), logout (204), same token refused (401) |
| HTTP verbs | QUERY, HEAD, PUT, PATCH all 200 |
| gRPC and idempotency | Order created; the repeat with the same key got 409 |
| Redis | 13 keys (cache and revoked session) |
| RabbitMQ | A broken message went to `notifications.orders.dead` |
| Kafka, outbox | Events read back from the topic; no unpublished outbox rows |
| GraphQL, SignalR | Query returned products; hub handshake succeeded |
| Load balancing | Both catalog instances handled the requests |

**Bug found and fixed:** SignalR returned 502 through the gateway. The Dockerfile started apps with `sh -c`, and `sh` drops environment variables that contain a hyphen (`catalog-hubs`). Changed to `bash -c`.
**Q:** What is the outbox pattern? **A:** Save the message in the same transaction as the data, publish it later from a background job.

### Stage 9: UIs
Angular http://localhost:4201, React http://localhost:5174. Login is in `deploy\.env`. Watch F12 > Network: the list is GET/QUERY, Add product is POST, +10% is PATCH, Delete is DELETE, Orders places and cancels, Sessions revokes. PUT has no button.
**Q:** What is CORS? **A:** A browser rule: another origin can be called only if that server allows it.

### Stage 10: Monitoring
`docker compose -f deploy/compose.yml --profile observability up -d`. Prometheus targets were up. Aspire (traces) :18888, Prometheus :9090, Grafana :3000.
**Q:** Logs vs metrics vs traces? **A:** What happened; how much or how fast; the path of one request.

### Stage 11: Kubernetes
`.\setup-k8s.cmd`, `.\k8s-open.cmd`, `.\smoke-test.cmd`. Scaled catalog to 3, did a rolling restart and a rollback, then returned to 2.
**Q:** Deployment vs StatefulSet? **A:** Deployment pods are interchangeable; StatefulSet pods keep a name and a disk.

### Stage 12: Extras
`azure-pipelines.yml` (CI/CD), `deploy/helm` (templated YAML), `deploy/terraform` (create infrastructure), `deploy/ansible` (configure servers). Nothing was deployed to a cloud.
**Q:** CI vs CD? **A:** CI builds and tests every change; CD delivers it to an environment.

### Stage 13: Checklist
| Item | Status |
|---|---|
| Tools, git safety, build, tests, migrations | Working |
| Build errors, SignalR through the gateway | Fixed |
| Docker Compose, database objects, labs | Working |
| Stage 8 parts, monitoring, Kubernetes | Working |
| Clicking through the two UIs | Not tested (pages and API answer 200) |
| Live stock update on screen through SignalR | Not tested |
| Ingress and autoscaling | Not tested (needs Helm and metrics-server) |
| CI/CD, Helm, Terraform, Ansible | Not tested (explained only) |
