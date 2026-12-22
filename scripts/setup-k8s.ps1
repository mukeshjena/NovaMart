# Runs the whole system on the Kubernetes of Docker Desktop. Safe to run again.
. "$PSScriptRoot\common.ps1"

Step 'Checking Docker and Kubernetes'
docker info --format '{{.ServerVersion}}'
Check 'Docker (is Docker Desktop running?)'
$context = kubectl config current-context
Check 'kubectl (enable Kubernetes in Docker Desktop settings, type kubeadm)'
if ($context -ne 'docker-desktop') {
    throw "kubectl points to '$context'. For safety this script only runs on 'docker-desktop'. Run: kubectl config use-context docker-desktop"
}

Initialize-Settings

Step 'Building the images'
docker compose -f deploy/compose.yml build
Check 'docker compose build'

Step 'Stopping Docker Compose containers to free memory and ports (data is kept)'
docker compose -f deploy/compose.yml down
Check 'docker compose down'
Stop-PracticeContainers

New-DatabaseScripts

Step 'Creating the namespace, secrets and workloads'
kubectl apply -f deploy/k8s/00-namespace-config.yml
Check 'Creating the namespace'
kubectl -n novamart delete secret novamart-secrets --ignore-not-found
kubectl -n novamart create secret generic novamart-secrets --from-env-file=deploy/secrets.env
Check 'Creating the secret'
kubectl apply -f deploy/k8s
Check 'kubectl apply'

Step 'Waiting for SQL Server in the cluster (the first time downloads the image)'
kubectl -n novamart rollout status statefulset/sqlserver --timeout=900s
Check 'SQL Server pod'
$ready = $false
for ($i = 0; $i -lt 60 -and -not $ready; $i++) {
    $answer = kubectl -n novamart exec sqlserver-0 -- bash -c '/opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P $MSSQL_SA_PASSWORD -l 2 -Q ''SELECT 1'' >/dev/null 2>&1 && echo ready || echo waiting'
    if ($answer -eq 'ready') { $ready = $true } else { Start-Sleep -Seconds 5 }
}
if (-not $ready) { throw 'SQL Server did not answer. See: kubectl -n novamart logs sqlserver-0' }

Step 'Creating the database'
kubectl -n novamart exec sqlserver-0 -- rm -rf /tmp/nmdb
kubectl -n novamart cp database sqlserver-0:/tmp/nmdb
Check 'Copying the SQL scripts into the pod'
foreach ($file in $SqlFiles) {
    Write-Host "-> $file"
    kubectl -n novamart exec sqlserver-0 -- bash -c (Get-SqlCommandLine $file '/tmp/nmdb')
    Check "SQL script $file"
}

Step 'Restarting the applications'
$apps = 'catalog', 'identity', 'ordering', 'notification', 'gateway', 'angular', 'react'
foreach ($app in $apps) { kubectl -n novamart rollout restart deployment $app }
foreach ($app in $apps) {
    kubectl -n novamart rollout status deployment $app --timeout=600s
    Check "Deployment $app (see: kubectl -n novamart logs deployment/$app)"
}
kubectl -n novamart get pods

Write-Host ''
Write-Host 'READY. Now run k8s-open.cmd to open the ports.' -ForegroundColor Green
