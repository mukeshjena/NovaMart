# Runs the whole system with Docker Compose. Safe to run again.
. "$PSScriptRoot\common.ps1"

Step 'Checking Docker'
docker info --format '{{.ServerVersion}}'
Check 'Docker (is Docker Desktop running?)'

Initialize-Settings
Stop-PracticeContainers

Step 'Starting SQL Server (the first time downloads the image)'
docker compose -f deploy/compose.yml up -d --wait sqlserver
Check 'Starting SQL Server'

New-DatabaseScripts

Step 'Creating the database'
foreach ($file in $SqlFiles) {
    Write-Host "-> $file"
    docker exec novamartfull-sql bash -c (Get-SqlCommandLine $file '/scripts')
    Check "SQL script $file"
}

Step 'Building and starting every container (several minutes the first time)'
docker compose -f deploy/compose.yml up -d --build
Check 'docker compose up'
docker compose -f deploy/compose.yml ps

Write-Host ''
Write-Host 'READY. Gateway http://localhost:5000  Angular http://localhost:4201  React http://localhost:5174' -ForegroundColor Green
Write-Host 'RabbitMQ page http://localhost:15672 (user novamart)'
Write-Host 'Admin login and all passwords are in deploy\.env'
