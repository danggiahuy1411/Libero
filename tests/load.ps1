if ($db -notmatch '^shoptest_[a-f0-9]{32}$' -or $api.HasExited) { throw 'Missing test environment' }
$sql = 'INSERT INTO "Users" ("Username","FullName","PasswordHash","RoleId","IsActive","CreatedAt","AccessVersion") SELECT ''load''||n, ''Reader ''||n, "PasswordHash","RoleId",true,now(),gen_random_uuid() FROM "Users",generate_series(1,100) n WHERE "Username"=''demo.customer''; UPDATE "Books" SET "StockQuantity"=20 WHERE "Id"=1;'
$null = Invoke-TestSql $sql
$tokens = foreach ($i in 1..100) {
    if ($i -in 26,51,76) { Start-Sleep 61 }
    Get-SessionToken "load$i"
}
Assert-Equal ($tokens | Sort-Object -Unique).Count 100
& "$PSScriptRoot/traffic.ps1"
