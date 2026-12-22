# NovaMart: instructions for Claude Code

## Architecture
- Microservices: Catalog (Clean Architecture), Identity (minimal APIs), Ordering, Notification worker, YARP gateway.
- One SQL Server database, one schema per service. Never query or join another service's schema.
- Dependencies point inwards: Api -> Infrastructure -> Application -> Domain -> SharedKernel.

## Commands
- Build: `dotnet build`   Tests: `dotnet test`
- Run all: `docker compose -f deploy/compose.yml up -d --build`

## Rules
- Business rules belong in Domain; controllers stay thin.
- Parameterised SQL only. Every async method takes a CancellationToken.
- Never commit secrets (`.env`, keys, passwords).
- Add or update a test for every behaviour change.
