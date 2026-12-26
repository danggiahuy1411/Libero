$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (!(Test-Path .env)) {
    "POSTGRES_PASSWORD=$([guid]::NewGuid().ToString('N'))", "DemoPassword=$([guid]::NewGuid().ToString('N'))" | Set-Content .env -Encoding ascii
}
$config = ConvertFrom-StringData (Get-Content .env -Raw)
$env:POSTGRES_PASSWORD = $config.POSTGRES_PASSWORD
$env:DemoPassword = $config.DemoPassword
$env:SeedDemo = 'true'
$env:Mail__Host = '127.0.0.1'
$env:Mail__Port = '11025'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = "Host=127.0.0.1;Port=55432;Database=libero;Username=libero;Password=$env:POSTGRES_PASSWORD"
docker compose up -d --wait
if ($LASTEXITCODE) { throw "PostgreSQL failed" }
dotnet run --project Libero.API --no-launch-profile --urls http://localhost:5000
