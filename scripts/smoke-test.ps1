# Calls the running system through the gateway: read products, log in, place an order.
. "$PSScriptRoot\common.ps1"
$e = Read-EnvFile 'deploy\.env'
$base = 'http://localhost:5000'

Step 'GET /api/products'
Invoke-RestMethod "$base/api/products" | ConvertTo-Json -Depth 4

Step 'POST /api/auth/login'
$body = @{ email = $e.ADMIN_EMAIL; password = $e.ADMIN_PASSWORD } | ConvertTo-Json
$login = Invoke-RestMethod "$base/api/auth/login" -Method Post -ContentType 'application/json' -Body $body
Write-Host "Logged in as $($login.email), roles: $($login.roles -join ', ')"
$headers = @{ Authorization = "Bearer $($login.accessToken)"; 'Idempotency-Key' = [guid]::NewGuid().ToString() }

Step 'POST /api/orders (uses gRPC, the outbox, RabbitMQ and Kafka)'
$order = @{ lines = @(@{ productId = '11111111-1111-1111-1111-111111111111'; quantity = 1 }) } | ConvertTo-Json -Depth 4
Invoke-RestMethod "$base/api/orders" -Method Post -Headers $headers -ContentType 'application/json' -Body $order | ConvertTo-Json -Depth 4

Write-Host ''
Write-Host 'All three calls worked.' -ForegroundColor Green
Write-Host 'See the message being consumed:'
Write-Host '  Docker:     docker compose -f deploy/compose.yml logs notification'
Write-Host '  Kubernetes: kubectl -n novamart logs deployment/notification'
