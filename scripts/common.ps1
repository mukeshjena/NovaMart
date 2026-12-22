# Helpers shared by the setup scripts.
$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
Set-Location $Root

function Step($text) { Write-Host ''; Write-Host "=== $text ===" -ForegroundColor Cyan }

# PowerShell does not stop when a command line program fails, so we check it ourselves.
function Check($what) { if ($LASTEXITCODE -ne 0) { throw "$what failed (exit code $LASTEXITCODE). Read the message above." } }

# A random value made of letters and digits (safe inside connection strings). 'Nm7' satisfies SQL Server's rule.
function New-Secret([int]$length) {
    $chars = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789'
    $bytes = New-Object byte[] $length
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    'Nm7' + (-join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] }))
}

function Read-EnvFile($path) {
    $values = @{}
    foreach ($line in Get-Content $path) {
        if ($line -match '^\s*([A-Za-z0-9_]+)=(.*)$') { $values[$Matches[1]] = $Matches[2].Trim() }
    }
    $values
}

# Creates deploy\.env once (never overwrites it) and derives the Kubernetes and Helm files from it.
function Initialize-Settings {
    Step 'Settings and passwords'
    if (-not (Test-Path 'deploy\.env')) {
        Set-Content -Path 'deploy\.env' -Encoding Ascii -Value @(
            "MSSQL_SA_PASSWORD=$(New-Secret 16)",
            "RABBIT_PASSWORD=$(New-Secret 16)",
            "JWT_KEY=$(New-Secret 61)",
            "WEBHOOK_SECRET=$(New-Secret 29)",
            "API_KEY=$(New-Secret 29)",
            'ADMIN_EMAIL=admin@novamart.local',
            "ADMIN_PASSWORD=$(New-Secret 13)")
        Write-Host 'Created deploy\.env with random passwords.'
    } else {
        Write-Host 'Using your existing deploy\.env.'
    }

    $e = Read-EnvFile 'deploy\.env'
    foreach ($key in 'MSSQL_SA_PASSWORD','RABBIT_PASSWORD','JWT_KEY','WEBHOOK_SECRET','API_KEY','ADMIN_EMAIL','ADMIN_PASSWORD') {
        if (-not $e[$key]) { throw "deploy\.env has no value for $key. Fill it in, or delete the file and run again." }
    }
    $sql = "Server=sqlserver,1433;Database=NovaMart;User Id=sa;Password=$($e.MSSQL_SA_PASSWORD);TrustServerCertificate=True"
    $rabbit = "amqp://novamart:$($e.RABBIT_PASSWORD)@rabbitmq:5672"

    Set-Content -Path 'deploy\secrets.env' -Encoding Ascii -Value @(
        "MSSQL_SA_PASSWORD=$($e.MSSQL_SA_PASSWORD)", "RABBIT_PASSWORD=$($e.RABBIT_PASSWORD)",
        "SQL_CONNECTION=$sql", "RABBIT_URL=$rabbit", "JWT_KEY=$($e.JWT_KEY)",
        "WEBHOOK_SECRET=$($e.WEBHOOK_SECRET)", "API_KEY=$($e.API_KEY)",
        "ADMIN_EMAIL=$($e.ADMIN_EMAIL)", "ADMIN_PASSWORD=$($e.ADMIN_PASSWORD)")
    Set-Content -Path 'deploy\app-secrets.env' -Encoding Ascii -Value @(   # only for the Helm chart
        "Jwt__Key=$($e.JWT_KEY)", "ConnectionStrings__NovaMart=$sql", "ConnectionStrings__RabbitMq=$rabbit",
        "Webhook__Secret=$($e.WEBHOOK_SECRET)", "ApiKey=$($e.API_KEY)")
}

# The containers of your earlier practice project use the same ports. STOP them (their data is kept).
function Stop-PracticeContainers {
    $old = @(docker ps -q --filter 'name=^novamart-')
    if ($old.Count -gt 0) {
        Write-Host 'Stopping the containers of your earlier NovaMart project (nothing is deleted)...'
        docker stop $old | Out-Null
    }
}

# Builds the services, creates the EF Core migrations if missing, and turns them into SQL files.
function New-DatabaseScripts {
    Step 'EF Core: build, migrations and SQL scripts'
    dotnet tool update --global dotnet-ef
    Check 'Installing dotnet-ef'
    $env:PATH += ";$env:USERPROFILE\.dotnet\tools"

    $catalogInfra = 'src\Services\Catalog\NovaMart.Catalog.Infrastructure'
    $catalogApi   = 'src\Services\Catalog\NovaMart.Catalog.Api'
    $identity     = 'src\Services\Identity\NovaMart.Identity.Api'
    $ordering     = 'src\Services\Ordering\NovaMart.Ordering.Api'

    foreach ($project in $catalogApi, $identity, $ordering,
             'src\Services\Notification\NovaMart.Notification.Worker', 'src\Gateway\NovaMart.Gateway') {
        dotnet build $project --nologo -v quiet
        Check "Building $project"
    }

    # Only for the design-time tools. No database connection is made with these values.
    $env:ConnectionStrings__NovaMart = 'Server=localhost,14333;Database=NovaMart;Integrated Security=True;TrustServerCertificate=True'
    $env:Jwt__Key = 'design-time-only-value-never-used-at-runtime-000'
    New-Item -ItemType Directory -Force 'database\generated' | Out-Null

    $contexts = @(
        @{ Name = 'catalog';  Project = $catalogInfra; Startup = $catalogApi; Folder = 'Persistence\Migrations'; Migration = 'InitialCatalog' },
        @{ Name = 'identity'; Project = $identity;     Startup = $identity;   Folder = 'Data\Migrations';        Migration = 'InitialIdentity' },
        @{ Name = 'ordering'; Project = $ordering;     Startup = $ordering;   Folder = 'Data\Migrations';        Migration = 'InitialOrdering' })

    foreach ($c in $contexts) {
        if (-not (Test-Path (Join-Path $c.Project $c.Folder))) {
            dotnet ef migrations add $c.Migration -p $c.Project -s $c.Startup -o $c.Folder.Replace('\', '/')
            Check "Adding the $($c.Name) migration"
        }
        # IDEMPOTENT script: safe to run again, it only applies what is missing.
        dotnet ef migrations script --idempotent -p $c.Project -s $c.Startup -o (Join-Path $Root "database\generated\$($c.Name).sql")
        Check "Creating the $($c.Name) SQL script"
    }
    Remove-Item Env:ConnectionStrings__NovaMart, Env:Jwt__Key
}

# Order matters: database and schemas, then tables (from EF), then views, procedures and the rest.
$SqlFiles = '00-create-database.sql', 'generated/catalog.sql', 'generated/identity.sql', 'generated/ordering.sql',
            '01-views.sql', '02-functions.sql', '03-procedures.sql', '04-triggers.sql',
            '05-indexes-and-seed.sql', '09-archive.sql'

function Get-SqlCommandLine($file, $folder) {
    $db = if ($file -like '00-*') { '' } else { '-d NovaMart ' }
    # The single quotes keep $MSSQL_SA_PASSWORD for the shell INSIDE the container.
    'exec /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $MSSQL_SA_PASSWORD -C -I -b ' + $db + "-i $folder/$file"
}
