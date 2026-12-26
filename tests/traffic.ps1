$book = Test-Api GET books/1 200 $tokens[0]
$payload = @{receiverName='Reader';shippingAddress='HCM';phone='0901234567';items=@(@{bookId=1;quantity=1;unitPrice=$book.price})}
$paths = 'books','cart','orders','notifications','books/1'
$timer = [Diagnostics.Stopwatch]::StartNew()
$waves = foreach ($round in 1..100) {
    $wave = [Diagnostics.Stopwatch]::StartNew()
    $tasks = foreach ($i in 0..99) {
        Send-Api GET $paths[($round+$i)%5] $tokens[$i]
    }
    [Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]$tasks)
    $wave.Elapsed.TotalMilliseconds
    foreach ($task in $tasks) {
        Assert-Equal ([int]$task.Result.StatusCode) 200
        $task.Result.Dispose()
    }
}
$timer.Stop()
$times = $waves | Sort-Object
Write-Host ('100 users, 10000 reads, {0:N1} req/s, wave p50 {1:N1} ms, p95 {2:N1} ms, p99 {3:N1} ms' -f (10000/$timer.Elapsed.TotalSeconds),$times[49],$times[94],$times[98])
$adds = foreach ($token in $tokens) { Send-Api POST cart/1 $token @{quantity=1} }
foreach ($task in $adds) {
    Assert-Equal ([int]$task.Result.StatusCode) 204
    $task.Result.Dispose()
}
$orders = foreach ($token in $tokens) { Send-Api POST orders $token $payload }
$codes = foreach ($task in $orders) {
    $response = $task.GetAwaiter().GetResult()
    [int]$response.StatusCode
    $response.Dispose()
}
Assert-Equal @($codes -eq 201).Count 20
Assert-Equal @($codes -eq 409).Count 80
$connections = [int](Invoke-TestSql "SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid()")
Write-Host "Connections after checkout: $connections"
if ($connections -gt 60) { throw 'API connection pool exceeded its test budget' }
Assert-Equal (Invoke-TestSql 'SELECT count(DISTINCT "CustomerId") FROM "Orders"') 20
Assert-Equal (Invoke-TestSql 'SELECT count(*) FROM "CartItems"') 80
Assert-Equal (Invoke-TestSql 'SELECT "StockQuantity" FROM "Books" WHERE "Id"=1') 0
Write-Host 'PASS 100 competing checkouts, 20 purchases, 80 conflicts, zero remaining stock'
