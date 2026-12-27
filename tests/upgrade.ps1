#requires -Version 7.0
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$db='shoptest_'+[guid]::NewGuid().ToString('N')
function Send-Schema([string]$sql) {
    $sql | docker compose exec -T db psql -X -U libero -d $db -Atq -v ON_ERROR_STOP=1
    if ($LASTEXITCODE) { throw 'Upgrade SQL failed' }
}
if (!(Test-Path ./obj/tools/dotnet-ef.exe)) {
    dotnet tool install dotnet-ef --version 10.0.15 --tool-path obj/tools
    if ($LASTEXITCODE) { throw 'EF tooling unavailable' }
}
$original=$env:ConnectionStrings__DefaultConnection
try {
    $env:ConnectionStrings__DefaultConnection='Host=localhost;Database=design;Username=libero'
    dotnet build Libero.API --no-restore -v:q
    if ($LASTEXITCODE) { throw 'API build failed' }
    & ./obj/tools/dotnet-ef migrations script 0 Commerce --no-build --project Libero.API --startup-project Libero.API -o obj/old12.sql
    if ($LASTEXITCODE) { throw 'Cannot generate 1.2 schema' }
    & ./obj/tools/dotnet-ef migrations script Commerce CatalogSearch --no-build --project Libero.API --startup-project Libero.API -o obj/upgrade12.sql
    if ($LASTEXITCODE) { throw 'Cannot generate upgrade SQL' }
    & ./obj/tools/dotnet-ef migrations script CatalogSearch Retail --no-build --project Libero.API --startup-project Libero.API -o obj/upgrade13.sql
    if ($LASTEXITCODE) { throw 'Cannot generate 1.4 SQL' }
}
finally { $env:ConnectionStrings__DefaultConnection=$original }
docker compose exec -T db createdb -U libero $db
if ($LASTEXITCODE) { throw 'Create test DB failed' }
try {
    Send-Schema (Get-Content obj/old12.sql -Raw)
    Send-Schema @'
INSERT INTO "Categories" ("Id","CategoryName") VALUES (101,'Test');
INSERT INTO "Users" ("Id","RoleId","Username","FullName","PasswordHash","IsActive","CreatedAt")
VALUES (101,1,'upgrade','Test','disabled',false,now());
INSERT INTO "Books" ("Id","CategoryId","Title","Author","Price","StockQuantity","IsActive","CreatedAt")
VALUES (101,101,'A','Test',10001,2,true,now()),(102,101,'B','Test',50002,1,true,now());
INSERT INTO "Orders" ("Id","CustomerId","OrderDate","TotalPrice","ShippingAddress","Phone","Status","Discount")
VALUES (101,101,now(),54003,'Test','0900000000','Completed',6000);
INSERT INTO "OrderDetails" ("OrderId","BookId","Quantity","UnitPrice") VALUES (101,101,1,10001),(101,102,1,50002);
'@
    Send-Schema (Get-Content obj/upgrade12.sql -Raw)
    Send-Schema (Get-Content obj/upgrade13.sql -Raw)
    $rights=Send-Schema 'SELECT "Rights" FROM "Users" WHERE "Id"=101;'
    if ($rights -ne '15') { throw 'Unexpected privileges on existing users' }
    $actual=Send-Schema @'
SELECT sum(d."AllocatedDiscount")=6000 AND sum(d."UnitPrice"*d."Quantity"-d."AllocatedDiscount")=max(o."TotalPrice")
AND count(d."UnitCost")=0 AND count(*)=2
FROM "OrderDetails" d JOIN "Orders" o ON o."Id"=d."OrderId" WHERE o."Id"=101;
'@
    if ($actual -ne 't') { throw 'Changed historical totals' }
    Write-Host 'PASS upgrade 1.2 via 1.3 to 1.4 with legacy discounted order'
}
finally {
    docker compose exec -T db dropdb -U libero $db
}
