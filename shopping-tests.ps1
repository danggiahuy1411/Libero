#requires -Version 7.0
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$db = 'shoptest_' + [guid]::NewGuid().ToString('N')
$conf = ConvertFrom-StringData (Get-Content .env -Raw)
function Invoke-TestSql([string]$sql) {
    $result = $sql | docker compose exec -T db psql -U libero -d $db -At -v ON_ERROR_STOP=1
    if ($LASTEXITCODE) { throw 'Test SQL failed' }
    return $result
}
function Assert-Equal($actual, $expected) {
    if ($actual -ne $expected) { throw "Expected $expected, got $actual" }
}
$client = [Net.Http.HttpClient]::new()
$client.BaseAddress = 'http://127.0.0.1:5189/api/'
function Send-Api($method,$path,$token,$body) {
    $req = [Net.Http.HttpRequestMessage]::new($method,$path)
    if ($token) { $req.Headers.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$token) }
    if ($body) { $req.Content = [Net.Http.StringContent]::new((ConvertTo-Json $body -Depth 8),[Text.Encoding]::UTF8,'application/json') }
    return $client.SendAsync($req)
}
function Test-Api($method,$path,$status,$token,$body) {
    $r = (Send-Api $method $path $token $body).GetAwaiter().GetResult()
    Write-Host "$method $path $([int]$r.StatusCode)"
    Assert-Equal ([int]$r.StatusCode) $status
    if ($r.IsSuccessStatusCode) { $r.Content.ReadAsStringAsync().Result | ConvertFrom-Json }
}
function Get-SessionToken($name) {
    (Test-Api POST auth/login 200 $null @{account=$name;password=$conf.DemoPassword}).accessToken
}
docker compose up -d --wait
if ($LASTEXITCODE) { throw 'Docker unavailable' }
docker compose exec -T db createdb -U libero $db
if ($LASTEXITCODE) { throw 'Database setup failed' }
try {
    $start = [Diagnostics.ProcessStartInfo]::new((Resolve-Path Libero.API/bin/Debug/net10.0/Libero.API.exe).Path)
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.Environment['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $start.Environment['ASPNETCORE_URLS'] = 'http://127.0.0.1:5189'
    $start.Environment['Logging__LogLevel__Default'] = 'Critical'
    $start.Environment['SeedDemo'] = 'true'
    $start.Environment['DemoPassword'] = $conf.DemoPassword
    $start.Environment['ConnectionStrings__DefaultConnection'] = "Host=127.0.0.1;Port=55432;Database=$db;Username=libero;Password=$($conf.POSTGRES_PASSWORD)"
    $api = [Diagnostics.Process]::Start($start)
    for ($i=0; $i -lt 60; $i++) {
        if ($api.HasExited) { throw 'Test API exited' }
        try { if ($client.GetAsync('cart').Result.StatusCode -eq 401) { break } } catch {}
        Start-Sleep -Milliseconds 500
    }
    if ($api.HasExited -or $i -eq 60) { throw 'Test API unavailable' }
    $a = Get-SessionToken demo.customer
    Test-Api POST auth/register 201 $null @{username='customer2';phone='0901234567';password=$conf.DemoPassword}
    $b = Get-SessionToken customer2
    Test-Api GET cart 403 (Get-SessionToken demo.staff)
    Test-Api GET orders 403 (Get-SessionToken demo.admin)
    $book = Test-Api GET books/1 200 $a
    Test-Api POST cart/1 400 $a @{quantity=0}
    Test-Api POST cart/1 409 $a @{quantity=999}
    Test-Api POST cart/1 204 $a @{quantity=1}
    Test-Api POST cart/1 204 $a @{quantity=1}
    Assert-Equal (Test-Api GET cart 200 (Get-SessionToken demo.customer)).quantity 2
    Assert-Equal @(Test-Api GET cart 200 $b).Count 0
    Test-Api POST cart/2 204 $a @{quantity=1}
    Test-Api DELETE cart/2 204 $a
    Test-Api PUT cart/1 204 $a @{quantity=$book.stockQuantity}
    Test-Api POST cart/1 204 $b @{quantity=$book.stockQuantity}
    $payload = @{receiverName='Customer';shippingAddress='HCM';phone='0901234567';items=@(@{bookId=1;quantity=$book.stockQuantity;unitPrice=1})}
    Test-Api POST orders 409 $a $payload
    $payload.items[0].unitPrice = $book.price
    $one = Send-Api POST orders $a $payload
    $two = Send-Api POST orders $b $payload
    $first = $one.GetAwaiter().GetResult()
    $second = $two.GetAwaiter().GetResult()
    Assert-Equal ((@([int]$first.StatusCode,[int]$second.StatusCode) | Sort-Object) -join ',') '201,409'
    if ($first.IsSuccessStatusCode) { $winner=$a; $loser=$b } else { $winner=$b; $loser=$a }
    Assert-Equal (Test-Api GET books/1 200 $a).stockQuantity 0
    Assert-Equal @(Test-Api GET cart 200 $winner).Count 0
    Assert-Equal @(Test-Api GET cart 200 $loser).Count 1
    $order = Test-Api GET orders 200 $winner
    Assert-Equal $order.totalPrice ($book.price * $book.stockQuantity)
    $path = "orders/$($order.id)"
    Test-Api GET $path 404 $loser
    Test-Api POST "$path/cancel" 404 $loser
    Test-Api POST "$path/cancel" 204 $winner
    Test-Api POST "$path/cancel" 409 $winner
    Assert-Equal (Test-Api GET $path 200 $winner).status Cancelled
    Assert-Equal (Test-Api GET books/1 200 $a).stockQuantity $book.stockQuantity
    Assert-Equal (Invoke-TestSql 'SELECT count(*) FROM "InventoryLogs" WHERE "OrderId" IS NOT NULL') 2
    Test-Api DELETE cart 204 $loser
    Test-Api POST orders 409 $loser $payload
    # A second checkout of the same multi-line cart must not place a duplicate order.
    $other = Test-Api GET books/2 200 $loser
    Test-Api POST cart/2 204 $loser @{quantity=2}
    Test-Api POST cart/1 204 $loser @{quantity=1}
    $payload.items = @(
        @{bookId=2;quantity=2;unitPrice=$other.price},
        @{bookId=1;quantity=1;unitPrice=$book.price}
    )
    $payload.phone = 'bad'
    Test-Api POST orders 400 $loser $payload
    $payload.phone = '0901234567'
    $one = Send-Api POST orders $loser $payload
    $two = Send-Api POST orders $loser $payload
    $codes = @([int]$one.Result.StatusCode,[int]$two.Result.StatusCode)
    Assert-Equal (($codes | Sort-Object) -join ',') '201,409'
    $purchase = Test-Api GET orders 200 $loser
    Assert-Equal $purchase.items.Count 2
    Assert-Equal $purchase.totalPrice ($book.price + 2 * $other.price)
    Assert-Equal $purchase.paymentMethod COD
    Assert-Equal (Test-Api GET books/2 200 $a).stockQuantity ($other.stockQuantity-2)
    $null = Invoke-TestSql 'UPDATE "Orders" SET "Status" = ''Confirmed'' WHERE "Status" = ''Pending'''
    Test-Api POST "orders/$($purchase.id)/cancel" 409 $loser
    Assert-Equal (Test-Api GET books/2 200 $a).stockQuantity ($other.stockQuantity-2)
    Write-Host 'Shopping integration tests passed'
} finally {
    $client.Dispose()
    if ($api -and !$api.HasExited) { $api.Kill(); $api.WaitForExit() }
    docker compose exec -T db dropdb -U libero $db
}
