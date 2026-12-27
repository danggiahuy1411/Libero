#requires -Version 7.0
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$id = 'publictest' + [guid]::NewGuid().ToString('N')
$folder = Join-Path $PWD "obj/$id"
New-Item -ItemType Directory $folder | Out-Null
$settings = @{
    LIBERO_DB_PASSWORD = [guid]::NewGuid().ToString('N')
    LIBERO_INITIAL_ADMIN_PASSWORD = [guid]::NewGuid().ToString('N')
    LIBERO_SECRET_DIR = $folder
    LIBERO_DOMAIN = 'localhost'
    LIBERO_MAIL_FROM = 'system@example.invalid'
    LIBERO_MAIL_TO = 'ops@example.invalid'
}
$previous = @{}
function Invoke-Lab {
    docker compose -p $id -f compose.release.yaml -f compose.public.yaml -f compose.public-test.yaml @args
    if ($LASTEXITCODE) { throw "Compose error: $args" }
}
function Wait-Alert([string]$subject) {
    for ($i=0; $i -lt 35; $i++) {
        $messages = (Invoke-RestMethod "$mail/api/v1/messages").messages
        if ($messages.Subject -contains "Libero $subject") { Write-Host "PASS email $subject"; return }
        Start-Sleep 3
    }
    throw "Missing $subject alert"
}
try {
    foreach ($key in $settings.Keys) {
        $previous[$key] = [Environment]::GetEnvironmentVariable($key)
        [Environment]::SetEnvironmentVariable($key,$settings[$key])
    }
    $password = docker run --rm rclone/rclone@sha256:62dae32d3bf7a5d665b6bdb184ae8a154f94a4ef3481de0172d9f25768166134 obscure $id
    if ($LASTEXITCODE) { throw 'Test key setup failed' }
    "[storage]`ntype = webdav`nurl = http://vault-test:8081/`nvendor = other`n[vault]`ntype = crypt`nremote = storage:archive`npassword = $password" | Set-Content "$folder/rclone.conf"
    'url = "smtp://mail-test:1025"' | Set-Content "$folder/smtp.conf"
    Invoke-Lab up -d --build --wait --wait-timeout 180
    $mail = 'http://' + (Invoke-Lab port mail-test 8025)
    $port = (Invoke-Lab port gateway 443).Split(':')[-1]
    Invoke-Lab cp gateway:/data/caddy/pki/authorities/local/root.crt "$folder/ca.crt"
    # The test-only CA has no online revocation service. Still check the CA and hostname.
    $curl = if ($IsWindows) { 'curl.exe' } else { 'curl' }
    $tlsOptions = @()
    if ($IsWindows) { $tlsOptions += '--ssl-revoke-best-effort' }
    $result = & $curl @tlsOptions --fail --silent --show-error --noproxy '*' --cacert "$folder/ca.crt" "https://localhost:$port/health"
    if ($LASTEXITCODE -or ($result | ConvertFrom-Json).status -ne 'ready') { throw 'TLS check failed' }
    Write-Host 'PASS HTTPS using isolated CA'
    $dump = @(Invoke-Lab exec -T backup ls /backups)[0]
    Invoke-Lab exec -T offsite rclone --config /run/secrets/rclone copyto "vault:libero/$dump" /tmp/restored.dump
    Invoke-Lab exec -T offsite cmp /tmp/restored.dump "/backups/$dump"
    Invoke-Lab cp offsite:/tmp/restored.dump "$folder/restored.dump"
    Invoke-Lab cp "$folder/restored.dump" backup:/tmp/restored.dump
    Invoke-Lab exec -T backup createdb restored
    Invoke-Lab exec -T backup pg_restore -e -d restored /tmp/restored.dump
    if ((Invoke-Lab exec -T backup psql -d restored -Atc 'SELECT count(*) FROM "Users"') -ne 1) { throw 'Restore failed' }
    Write-Host 'PASS encrypted WebDAV round trip and PostgreSQL restore'
    Invoke-Lab stop api
    Wait-Alert api_down
    Invoke-Lab start api
    Wait-Alert healthy
} catch {
    Invoke-Lab logs --tail 6 gateway offsite alerts monitor
    throw
} finally {
    try { Invoke-Lab down -v --rmi local }
    finally { foreach ($key in $previous.Keys) { [Environment]::SetEnvironmentVariable($key,$previous[$key]) } }
}
