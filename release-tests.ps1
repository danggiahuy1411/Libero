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
    $dump = @(Invoke-Stack exec -T backup ls -t /backups)[0]
    if ($dump -notmatch '^libero-[0-9TZ]+[.]dump$') { throw 'Missing automatic backup' }
    Invoke-Stack exec -T backup createdb restore_test
    Invoke-Stack exec -T backup pg_restore -e -d restore_test "/backups/$dump"
    $count = Invoke-Stack exec -T backup psql -d restore_test -Atc 'SELECT count(*) FROM "Users"'
    if ($count -ne 1) { throw 'Restored users mismatch' }
    Invoke-Stack exec -T monitor grep -qx healthy /tmp/status
    Write-Host 'PASS automatic backup, isolated restore and monitor'
    # Simulate older generations only inside this disposable Compose project.
    Invoke-Stack exec -T backup sh -ec 'cd /backups; for n in $(seq 1 15); do echo old > "libero-test-$n.dump"; touch -t 202001010101 "libero-test-$n.dump"; done'
    Invoke-Stack exec -T backup sh /ops/backup.sh now
    $files = @(Invoke-Stack exec -T backup ls /backups)
    if ($files.Count -ne 14 -or $files -notcontains $dump) { throw 'Backup rotation failed' }
    Write-Host 'PASS latest 14 backups retained'
    Invoke-Stack stop api
    for ($attempt = 0; $attempt -lt 15; $attempt++) {
        if ((Invoke-Stack exec -T monitor cat /tmp/status) -eq 'api_down') { break }
        Start-Sleep 3
    }
    if ($attempt -eq 15) { throw 'API outage not detected' }
    Write-Host 'PASS monitor detected API outage'
    $env:LIBERO_INITIAL_ADMIN_PASSWORD = $null
    Invoke-Stack up -d --wait --wait-timeout 120 api
    for ($attempt = 0; $attempt -lt 15; $attempt++) {
        if ((Invoke-Stack exec -T monitor cat /tmp/status) -eq 'healthy') { break }
        Start-Sleep 3
    }
    if ($attempt -eq 15) { throw 'Monitor did not recover' }
    Write-Host 'PASS API recovery detected'
    $url = 'http://' + (Invoke-Stack port api 8080)
    Test-Admin
    Write-Host 'PASS Production health, empty catalog and persistent admin after removing bootstrap password'
} catch {
    Invoke-Stack logs --tail 10 backup monitor
    throw
} finally {
    try { Invoke-Stack down -v --rmi local }
    finally {
        foreach ($key in $previous.Keys) { [Environment]::SetEnvironmentVariable($key,$previous[$key]) }
    }
}
