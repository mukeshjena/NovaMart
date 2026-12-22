# Runs every setup stage in one window, explaining each step.
# Resume after a failure with:  .\scripts\watch-all.ps1 -From 6
param([int]$From = 0, [int]$To = 13, [string]$Log = "$env:TEMP\novamart-watch.log")

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $Root
$results = [System.Collections.Generic.List[string]]::new()

function Say([string]$text, $color = 'Gray') { Write-Host $text -ForegroundColor $color; Add-Content -LiteralPath $Log $text }
function Stage($n, $title, $why, $question, $answer) {
    Say ''; Say ('=' * 78) Cyan; Say "STAGE $n : $title" Cyan; Say "Why: $why" White
    Say "Interview: $question" Yellow; Say "Answer:    $answer" Yellow; Say ('=' * 78) Cyan
}
# Shows the command, runs it, shows its output live and stops the script if it fails.
function Run([string]$what, [scriptblock]$command) {
    Say ''; Say "--- $what" Green; Say "PS> $($command.ToString().Trim())" DarkGray
    $global:LASTEXITCODE = 0
    & $command *>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath $Log -Append | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "'$what' failed with exit code $LASTEXITCODE" }
}
function Pass([string]$name, [bool]$ok, [string]$detail = '') {
    $line = "{0,-10} {1} {2}" -f $(if ($ok) { 'WORKING' } else { 'CHECK' }), $name, $detail
    $results.Add($line); Say $line $(if ($ok) { 'Green' } else { 'Red' })
}
function Env-Values {
    $v = @{}
    foreach ($l in Get-Content 'deploy\.env') { if ($l -match '^\s*(\w+)=(.*)$') { $v[$Matches[1]] = $Matches[2].Trim() } }
    $v
}
function Wait-Api {
    Say 'Waiting for the gateway on port 5000...'
    for ($i = 0; $i -lt 90; $i++) {
        try {
            Invoke-RestMethod 'http://localhost:5000/api/products' -TimeoutSec 3 | Out-Null
            $body = @{ email = 'nobody@novamart.local'; password = 'wrong-password' } | ConvertTo-Json
            $r = Invoke-WebRequest 'http://localhost:5000/api/auth/login' -Method Post -Body $body -ContentType 'application/json' -SkipHttpErrorCheck -TimeoutSec 3
            if ($r.StatusCode -eq 401) { return }
        } catch { }
        Start-Sleep -Seconds 3
    }
    throw 'The API did not become ready in time.'
}
function Sql([string]$query) {
    "SET NOCOUNT ON;`n$query`nGO" | docker exec -i novamartfull-sql bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -I -b -W -s "|" -d NovaMart'
}

$stage = $From
try {
if ($From -le 0 -and $To -ge 0) {
    $stage = 0
    Stage 0 'Clean up the old Docker items' 'Start from nothing, so you see every step happen.' `
        'What is the difference between an image and a container?' 'An image is a read-only template. A container is a running copy of it.'
    Say 'KEPT on purpose: volume novamart_sqldata (your earlier hand-built database).' Yellow
    Run 'Before' { docker ps -a --filter 'name=novamart' --format 'table {{.Names}}\t{{.Status}}' }
    Run 'Remove NovaMart containers, network and volumes' { docker compose -f deploy/compose.yml --profile observability down -v --remove-orphans }
    Run 'Remove the images built for NovaMart' {
        $images = docker images 'novamart/*' --format '{{.Repository}}:{{.Tag}}'
        if ($images) { docker rmi $images } else { 'No NovaMart images.' }
    }
    Run 'Remove the Kubernetes namespace if it exists' { kubectl --context docker-desktop delete namespace novamart --ignore-not-found }
    Run 'After' { docker ps -a --filter 'name=novamart'; docker volume ls }
}
if ($From -le 1 -and $To -ge 1) {
    $stage = 1
    Stage 1 'Check the tools' 'So later errors are about the code, not the laptop.' `
        'SDK vs runtime?' 'The runtime only runs apps. The SDK also builds, tests and publishes them.'
    Run '.NET SDK' { dotnet --list-sdks }
    Run 'Docker' { docker version --format 'client {{.Client.Version}} / server {{.Server.Version}}'; docker info --format '{{.NCPU}} CPUs, {{.MemTotal}} bytes of memory' }
    Run 'Kubernetes' { kubectl --context docker-desktop get nodes }
    Run 'git and GitHub CLI' { git --version; gh --version }
    Pass 'Tools installed' $true
}
if ($From -le 2 -and $To -ge 2) {
    $stage = 2
    Stage 2 'Tour of the solution' 'Know where each idea lives (details in docs\SETUP-NOTES.md).' `
        'What is Clean Architecture?' 'Dependencies point inwards: Api -> Infrastructure -> Application -> Domain.'
    Run 'Projects' { dotnet sln NovaMart.slnx list }
    Run 'Catalog Domain depends on' { dotnet list src\Services\Catalog\NovaMart.Catalog.Domain reference }
    Run 'Catalog Api depends on' { dotnet list src\Services\Catalog\NovaMart.Catalog.Api reference }
}
if ($From -le 3 -and $To -ge 3) {
    $stage = 3
    Stage 3 'Git safety' 'A password pushed to GitHub must be treated as stolen.' `
        'How do you keep secrets out of git?' 'List them in .gitignore, and use a secret store in real environments.'
    Run 'Branch' { git branch --show-current }
    Run 'Secret files are ignored' { git check-ignore -v deploy/.env deploy/secrets.env deploy/app-secrets.env }
    Run 'Changes not committed yet' { git status --short }
    $tracked = git ls-files 'deploy/.env' 'deploy/secrets.env' 'deploy/app-secrets.env'
    Pass 'Secrets are not tracked by git' (-not $tracked)
}
if ($From -le 4 -and $To -ge 4) {
    $stage = 4
    Stage 4 'Build and test' 'Find code errors before building containers.' `
        'Unit test vs integration test?' 'A unit test checks one class alone. An integration test runs several parts together.'
    Run 'Build' { dotnet build NovaMart.slnx --nologo -v quiet }
    Run 'Tests' { dotnet test NovaMart.slnx --nologo --no-build }
    Pass 'Build and unit tests' $true
}
if ($From -le 5 -and $To -ge 5) {
    $stage = 5
    Stage 5 'Do the migrations match the code?' 'A migration describes the tables. It must match the C# model.' `
        'What is an EF Core migration?' 'Versioned C# that moves the database schema from one model version to the next.'
    $env:ConnectionStrings__NovaMart = 'Server=localhost,14333;Database=NovaMart;Integrated Security=True;TrustServerCertificate=True'
    $env:Jwt__Key = 'design-time-only-value-never-used-at-runtime-000'
    Run 'Catalog' { dotnet ef migrations has-pending-model-changes -p src\Services\Catalog\NovaMart.Catalog.Infrastructure -s src\Services\Catalog\NovaMart.Catalog.Api }
    Run 'Identity' { dotnet ef migrations has-pending-model-changes -p src\Services\Identity\NovaMart.Identity.Api }
    Run 'Ordering' { dotnet ef migrations has-pending-model-changes -p src\Services\Ordering\NovaMart.Ordering.Api }
    Remove-Item Env:ConnectionStrings__NovaMart, Env:Jwt__Key
    Pass 'Migrations match the model' $true
}
if ($From -le 6 -and $To -ge 6) {
    $stage = 6
    Stage 6 'Run everything with Docker Compose' 'One command builds the images and starts all containers.' `
        'Why multi-stage Docker builds?' 'Build with the big SDK image, ship only the small runtime image.'
    Say @'
scripts\setup-docker.ps1, section by section:
  1. Checking Docker        - stops early if Docker Desktop is not running.
  2. Initialize-Settings    - reads deploy\.env and writes the Kubernetes secrets file from it.
  3. Stop practice containers
  4. Start SQL Server only  - waits until its health check passes.
  5. EF Core                - builds, adds missing migrations, writes repeatable SQL scripts.
  6. Creating the database  - runs 00, the EF scripts, views, functions, procedures, triggers, seed, archive.
  7. Build and start        - docker compose up -d --build
'@
    Run 'setup-docker.cmd' { .\setup-docker.cmd }
    Wait-Api
    Run 'Containers' { docker compose -f deploy/compose.yml ps }
    Pass 'Docker Compose system' $true
}
if ($From -le 7 -and $To -ge 7) {
    $stage = 7
    Stage 7 'Look inside the database' 'See the SQL objects with real queries, then run the practice labs.' `
        'View vs stored procedure?' 'A view is a saved SELECT. A procedure can take parameters and change data.'
    Run 'Schemas and tables' { Sql "SELECT s.name AS [schema], t.name AS [table] FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id ORDER BY 1,2;" }
    Run 'Views, functions, procedures, triggers' { Sql "SELECT SCHEMA_NAME(schema_id) AS [schema], name, type_desc FROM sys.objects WHERE type IN ('V','FN','IF','TF','P','TR') AND is_ms_shipped=0 ORDER BY type_desc, name;" }
    Run 'Indexes' { Sql "SELECT SCHEMA_NAME(o.schema_id)+'.'+o.name AS [table], i.name AS [index], i.type_desc, i.is_unique FROM sys.indexes i JOIN sys.objects o ON o.object_id=i.object_id WHERE o.type='U' AND i.name IS NOT NULL ORDER BY 1,2;" }
    Run 'Sample data' { Sql "SELECT Name, Sku, Price, Stock FROM catalog.Products;" }
    Say 'Lab 06: query optimisation. Watch "logical reads" drop after each index (1 million rows, takes a while).' White
    Run '06 performance lab' { .\database\run.cmd 06-performance-lab.sql }
    Say 'Lab 07: transactions. The error shown in part 1 is expected: it proves the rollback.' White
    Run '07 transactions lab' { .\database\run.cmd 07-transactions-lab.sql }
    Say 'Lab 08: joins, grouping, window functions and other interview queries.' White
    Run '08 queries lab' { .\database\run.cmd 08-queries-lab.sql }
    Say 'Lab 10: least privilege. One database login per service, limited to its own schema.' White
    Run '10 security' {
        $p = 'Lab9' + [guid]::NewGuid().ToString('N')
        docker exec novamartfull-sql bash -c ('/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -I -b -v CatalogPwd="' + $p + '" IdentityPwd="' + $p + '" OrderingPwd="' + $p + '" -i /scripts/10-security.sql')
    }
    Pass 'SQL objects and labs 06, 07, 08, 10' $true
}
if ($From -le 8 -and $To -ge 8) {
    $stage = 8
    Stage 8 'Prove that each part works' 'Running is not the same as working.' `
        'What is the outbox pattern?' 'Save the message in the same transaction as the data, then publish it from a background job.'
    Wait-Api
    $e = Env-Values
    $base = 'http://localhost:5000'
    Run 'Smoke test: read, log in, place an order' { .\smoke-test.cmd }

    Say "`n--- JWT login, then revoke the session" Green
    $cred = @{ email = $e.ADMIN_EMAIL; password = $e.ADMIN_PASSWORD } | ConvertTo-Json
    $login = Invoke-RestMethod "$base/api/auth/login" -Method Post -ContentType 'application/json' -Body $cred
    $auth = @{ Authorization = "Bearer $($login.accessToken)" }
    Say "Got a token with role: $($login.roles -join ',')"
    $a = (Invoke-WebRequest "$base/api/auth/sessions" -Headers $auth -SkipHttpErrorCheck).StatusCode
    $b = (Invoke-WebRequest "$base/api/auth/logout" -Method Post -Headers $auth -SkipHttpErrorCheck).StatusCode
    $c = (Invoke-WebRequest "$base/api/auth/sessions" -Headers $auth -SkipHttpErrorCheck).StatusCode
    Say "sessions=$a  logout=$b  same token again=$c (401 means the revoke works)"
    Pass 'JWT login and session revoke' ($a -eq 200 -and $b -eq 204 -and $c -eq 401)

    $login = Invoke-RestMethod "$base/api/auth/login" -Method Post -ContentType 'application/json' -Body $cred
    $auth = @{ Authorization = "Bearer $($login.accessToken)" }

    Say "`n--- HTTP verbs: QUERY, HEAD, PUT, PATCH" Green
    $q = Invoke-WebRequest "$base/api/products/search" -CustomMethod QUERY -ContentType 'application/json' -Body '{"term":"Laptop"}' -SkipHttpErrorCheck
    Say "QUERY  -> $($q.StatusCode) $($q.Content)"
    $id = '11111111-1111-1111-1111-111111111111'
    $h = Invoke-WebRequest "$base/api/products/$id" -Method Head -SkipHttpErrorCheck
    Say "HEAD   -> $($h.StatusCode) ETag $($h.Headers.ETag)"
    $p = Invoke-RestMethod "$base/api/products/$id"
    $put = Invoke-WebRequest "$base/api/products/$id" -Method Put -Headers $auth -ContentType 'application/json' -Body (@{ name = $p.name; category = $p.category; price = $p.price; stock = $p.stock } | ConvertTo-Json) -SkipHttpErrorCheck
    $patch = Invoke-WebRequest "$base/api/products/$id" -Method Patch -Headers $auth -ContentType 'application/json' -Body (@{ stock = $p.stock } | ConvertTo-Json) -SkipHttpErrorCheck
    Say "PUT    -> $($put.StatusCode)"; Say "PATCH  -> $($patch.StatusCode)"
    Pass 'QUERY, HEAD, PUT, PATCH' ($q.StatusCode -eq 200 -and $h.StatusCode -eq 200 -and $put.StatusCode -eq 200 -and $patch.StatusCode -eq 200)

    Say "`n--- gRPC: Ordering asks Catalog to reserve stock. Idempotency: the same key sent twice" Green
    $key = [guid]::NewGuid().ToString()
    $headers = @{ Authorization = $auth.Authorization; 'Idempotency-Key' = $key }
    $order = '{"lines":[{"productId":"11111111-1111-1111-1111-111111111111","quantity":1}]}'
    $o1 = Invoke-WebRequest "$base/api/orders" -Method Post -Headers $headers -ContentType 'application/json' -Body $order -SkipHttpErrorCheck
    $o2 = Invoke-WebRequest "$base/api/orders" -Method Post -Headers $headers -ContentType 'application/json' -Body $order -SkipHttpErrorCheck
    Say "first=$($o1.StatusCode)  repeat=$($o2.StatusCode)"
    Say "$($o1.Content)"
    Pass 'gRPC stock reservation' ($o1.StatusCode -eq 201)
    Pass 'Idempotency key blocks a repeat' ($o2.StatusCode -ne 201) "(repeat answered $($o2.StatusCode))"

    Invoke-RestMethod "$base/api/products" | Out-Null
    Run 'Redis keys (cache and revoked session)' { docker exec novamartfull-redis redis-cli --scan }
    $keys = docker exec novamartfull-redis redis-cli --scan
    Pass 'Redis cache keys' (@($keys).Count -gt 0) "($(@($keys).Count) keys)"

    Say "`n--- RabbitMQ: publish a broken message, it must land in the dead letter queue" Green
    $basic = @{ Authorization = 'Basic ' + [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes("novamart:$($e.RABBIT_PASSWORD)")) }
    $bad = @{ properties = @{ message_id = [guid]::NewGuid().ToString() }; routing_key = 'order.placed'; payload = 'this is not json'; payload_encoding = 'string' } | ConvertTo-Json
    $pub = Invoke-RestMethod 'http://localhost:15672/api/exchanges/%2F/novamart.events/publish' -Method Post -Headers $basic -ContentType 'application/json' -Body $bad
    Say "routed to a queue: $($pub.routed)"
    Start-Sleep -Seconds 6
    Run 'Queues' { docker exec novamartfull-rabbit rabbitmqctl list_queues name messages consumers }
    $dead = docker exec novamartfull-rabbit rabbitmqctl list_queues name messages --quiet --no-table-headers | Where-Object { $_ -like 'notifications.orders.dead*' }
    Pass 'RabbitMQ queue and dead letter queue' ([bool]($dead -and [int](($dead -split '\s+')[-1]) -ge 1)) "($dead)"

    Say "`n--- Kafka: read the order events again from the start (waits about 10 seconds)" Green
    $messages = docker exec novamartfull-kafka /opt/kafka/bin/kafka-console-consumer.sh --bootstrap-server kafka:19092 --topic novamart.orders --from-beginning --timeout-ms 10000 2>$null
    $messages | ForEach-Object { Say $_ }
    Pass 'Kafka topic messages' (@($messages | Where-Object { $_ -like '*OrderId*' }).Count -gt 0)

    Run 'Outbox rows (ProcessedAtUtc filled = published)' { Sql "SELECT TOP 5 Type, Attempts, OccurredAtUtc, ProcessedAtUtc FROM ordering.OutboxMessages ORDER BY OccurredAtUtc DESC;" }
    $waiting = (Sql "SELECT COUNT(*) FROM ordering.OutboxMessages WHERE ProcessedAtUtc IS NULL;" | Where-Object { $_ -match '^\d+$' } | Select-Object -Last 1)
    Pass 'Outbox published' ("$waiting" -eq '0')
    Run 'Notification worker log' { docker compose -f deploy/compose.yml logs notification --tail 15 }

    Say "`n--- GraphQL: ask only for the fields you need" Green
    $g = Invoke-RestMethod 'http://localhost:5080/graphql' -Method Post -ContentType 'application/json' -Body '{"query":"{ products(pageSize: 3) { totalCount items { name price stock } } }"}'
    Say ($g | ConvertTo-Json -Depth 6)
    Pass 'GraphQL' ([bool]$g.data.products.totalCount)

    Say "`n--- SignalR: the hub handshake through the gateway" Green
    $n = Invoke-RestMethod "$base/hubs/stock/negotiate?negotiateVersion=1" -Method Post
    Say "transports offered: $($n.availableTransports.transport -join ', ')"
    Pass 'SignalR handshake' ([bool]$n.connectionId) '(watch live stock in the UI for the full proof)'

    Say "`n--- Load balancing: 20 searches, then count which catalog instance handled them" Green
    $since = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    1..20 | ForEach-Object { Invoke-RestMethod "$base/api/products?term=lb$_" | Out-Null }
    Start-Sleep -Seconds 2
    $one = @(docker compose -f deploy/compose.yml logs catalog1 --since $since | Select-String 'term=lb|Cache miss|SearchProducts').Count
    $two = @(docker compose -f deploy/compose.yml logs catalog2 --since $since | Select-String 'term=lb|Cache miss|SearchProducts').Count
    Say "catalog1 log lines: $one   catalog2 log lines: $two"
    Pass 'Gateway load balancing' ($one -gt 0 -and $two -gt 0) "($one / $two)"
}
if ($From -le 9 -and $To -ge 9) {
    $stage = 9
    Stage 9 'The two web apps' 'See the same API used by Angular and React.' `
        'What is CORS?' 'A browser rule: a page may call another origin only if that server allows it.'
    Say @'
Log in with ADMIN_EMAIL and ADMIN_PASSWORD from deploy\.env. Open F12 > Network to see the verbs.
  Products page   -> GET (the list), QUERY (search/filter)
  Add product     -> POST
  +10% button     -> PATCH
  Delete button   -> DELETE
  Add to cart, then Orders page -> POST /api/orders, and cancel
  Sessions page   -> GET and DELETE sessions
PUT has no button; stage 8 called it directly.
'@ White
    Start-Process 'http://localhost:4201'; Start-Process 'http://localhost:5174'
}
if ($From -le 10 -and $To -ge 10) {
    $stage = 10
    Stage 10 'Monitoring' 'In production you need logs, metrics and traces to find problems.' `
        'Logs vs metrics vs traces?' 'Logs say what happened, metrics say how much or how fast, traces follow one request.'
    Run 'Start Aspire, Prometheus and Grafana' { docker compose -f deploy/compose.yml --profile observability up -d }
    Start-Sleep -Seconds 20
    1..15 | ForEach-Object { Invoke-RestMethod 'http://localhost:5000/api/products' | Out-Null }
    Start-Sleep -Seconds 15
    $up = Invoke-RestMethod 'http://localhost:9090/api/v1/query?query=up'
    $up.data.result | ForEach-Object { Say "Prometheus target $($_.metric.instance) up=$($_.value[1])" }
    Pass 'Prometheus metrics' (@($up.data.result | Where-Object { $_.value[1] -eq '1' }).Count -ge 4)
    Run 'Aspire login link (traces)' { docker compose -f deploy/compose.yml logs aspire | Select-String 'login\?t=' | Select-Object -Last 1 }
    Say 'Aspire http://localhost:18888   Prometheus http://localhost:9090   Grafana http://localhost:3000 (admin/admin)' White
}
if ($From -le 11 -and $To -ge 11) {
    $stage = 11
    Stage 11 'Kubernetes' 'Kubernetes restarts, scales and updates containers for you.' `
        'Deployment vs StatefulSet?' 'Deployment pods are interchangeable. StatefulSet pods keep a fixed name and disk, like SQL Server.'
    Say @'
Files in deploy\k8s:
  00-namespace-config.yml  a namespace and non-secret settings (ConfigMap)
  10-infrastructure.yml    SQL Server, Redis, RabbitMQ and friends
  20-apps.yml              the .NET services: Deployments and Services
  25-clients.yml           Angular and React
  30-ingress-hpa.yml       one entry address and autoscaling
scripts\setup-k8s.ps1: build images, stop Compose, make the secret, apply the YAML,
wait for SQL Server, create the database inside it, restart the apps.
'@ White
    Run 'Stop Docker Compose, including monitoring' { docker compose -f deploy/compose.yml --profile observability down }
    Run 'setup-k8s.cmd' { .\setup-k8s.cmd }
    Run 'Open the ports (four small windows)' { .\k8s-open.cmd }
    Wait-Api
    Run 'Smoke test on Kubernetes' { .\smoke-test.cmd }
    Run 'Pods' { kubectl -n novamart get pods -o wide }
    Run 'Services' { kubectl -n novamart get svc }
    Run 'Logs' { kubectl -n novamart logs deployment/notification --tail 10 }
    Run 'Scale catalog to 3' { kubectl -n novamart scale deployment/catalog --replicas=3; kubectl -n novamart rollout status deployment/catalog --timeout=300s; kubectl -n novamart get pods }
    Run 'Rolling update (new pods start before old ones stop)' { kubectl -n novamart rollout restart deployment/catalog; kubectl -n novamart rollout status deployment/catalog --timeout=300s }
    Run 'History' { kubectl -n novamart rollout history deployment/catalog }
    Run 'Rollback' { kubectl -n novamart rollout undo deployment/catalog; kubectl -n novamart rollout status deployment/catalog --timeout=300s }
    Run 'Back to 2 replicas' { kubectl -n novamart scale deployment/catalog --replicas=2 }
    Pass 'Kubernetes deploy, scale, update, rollback' $true
}
if ($From -le 12 -and $To -ge 12) {
    $stage = 12
    Stage 12 'Extras (explained, not deployed)' 'Interviewers ask how code reaches production.' `
        'CI vs CD?' 'CI builds and tests every change. CD delivers the tested build to an environment.'
    Say @'
azure-pipelines.yml       CI/CD: the steps a server runs on each push.
deploy\helm\novamart      Helm: one template for Kubernetes YAML, with values per environment.
deploy\terraform          Infrastructure as code: describes the resources to create.
deploy\ansible            Configures existing servers with a playbook.
Ingress and autoscaling need Helm and metrics-server to be installed. Not done without your permission.
Nothing is deployed to any cloud.
'@ White
    $results.Add('NOT TESTED Ingress and autoscaling (needs Helm and metrics-server)')
    $results.Add('NOT TESTED CI/CD, Terraform, Ansible, Helm (explained only)')
}
if ($From -le 13 -and $To -ge 13) {
    $stage = 13
    Say ''; Say 'CHECKLIST (this run)' Cyan
    $results | ForEach-Object { Say $_ }
    Say 'The app is running on Kubernetes now: http://localhost:4201 and http://localhost:5174' Green
    Say 'Nothing was pushed to GitHub.' Yellow
}
Say "DONE stages $From-$To" Green
}
catch {
    Say ''; Say "FAILED at stage $stage : $($_.Exception.Message)" Red
    Say 'Leave this window open. Claude reads the log, fixes the cause and resumes from this stage.' Yellow
}
