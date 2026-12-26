#requires -Version 7.0
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$project = 'liberotest' + [guid]::NewGuid().ToString('N')
$secret = [guid]::NewGuid().ToString('N')
$previous = @{}
foreach ($key in 'LIBERO_DB_PASSWORD','LIBERO_INITIAL_ADMIN_PASSWORD','LIBERO_PORT') {
    $previous[$key] = [Environment]::GetEnvironmentVariable($key)
}
function Invoke-Stack {
    docker compose -p $project -f compose.release.yaml @args
    if ($LASTEXITCODE) { throw "Compose failed: $args" }
}
function Test-Admin {
    $login = Invoke-RestMethod "$url/api/auth/login" -Method Post -ContentType application/json -Body (
        @{account='admin';password=$secret} | ConvertTo-Json)
    if ($login.roleName -ne 'Admin') { throw 'Initial role mismatch' }
    $catalog = Invoke-RestMethod "$url/api/admin/catalog" -Headers @{Authorization="Bearer $($login.accessToken)"}
    if ($catalog.books.Count -ne 0) { throw 'Demo data loaded' }
}
try {
    $env:LIBERO_DB_PASSWORD = [guid]::NewGuid().ToString('N')
    $env:LIBERO_INITIAL_ADMIN_PASSWORD = $secret
    $env:LIBERO_PORT = '0'
    Invoke-Stack up -d --wait --build --wait-timeout 120
    $url = 'http://' + (Invoke-Stack port api 8080)
    if ((Invoke-RestMethod "$url/health").status -ne 'ready') { throw 'API unavailable' }
    Test-Admin
    $env:LIBERO_INITIAL_ADMIN_PASSWORD = $null
    Invoke-Stack up -d --wait --wait-timeout 120
    $url = 'http://' + (Invoke-Stack port api 8080)
    Test-Admin
    Write-Host 'PASS Production health, empty catalog and persistent admin after removing bootstrap password'
} finally {
    try { Invoke-Stack down -v --rmi local }
    finally {
        foreach ($key in $previous.Keys) { [Environment]::SetEnvironmentVariable($key,$previous[$key]) }
    }
}
