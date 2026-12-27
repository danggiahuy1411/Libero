#requires -Version 7.0
param([switch]$WithWpf, [switch]$AuthOnly, [switch]$LoadTest, [switch]$RetailTest, [switch]$CatalogTest, [switch]$CustomerOnly)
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
    $configuration = if ($LoadTest) { 'Release' } else { 'Debug' }
    $start = [Diagnostics.ProcessStartInfo]::new((Resolve-Path Libero.API/bin/$configuration/net10.0/Libero.API.exe).Path)
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.Environment['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $start.Environment['ASPNETCORE_URLS'] = 'http://127.0.0.1:5189'
    $start.Environment['Logging__LogLevel__Default'] = 'Critical'
    $start.Environment['Mail__Host'] = '127.0.0.1'
    $start.Environment['Mail__Port'] = '11025'
    if ($CustomerOnly) {
        $testSecret = [guid]::NewGuid().ToString('N')
        $start.Environment['Vnpay__Secret'] = $testSecret
        $start.Environment['Vnpay__Merchant'] = 'TEST0001'
        $start.Environment['Vnpay__ReturnUrl'] = 'https://example.test/return'
    }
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
    Assert-Equal (Test-Api GET /health 200).status ready
    if ($RetailTest) {
        & "$PSScriptRoot/tests/retail.ps1"
        return
    }
    if ($CatalogTest) {
        & "$PSScriptRoot/tests/catalog-scale.ps1"
        return
    }
    if ($CustomerOnly) {
        & "$PSScriptRoot/tests/customer.ps1"
        return
    }
    if ($LoadTest) {
        & "$PSScriptRoot/tests/load.ps1"
        return
    }
    if ($AuthOnly) {
        & "$PSScriptRoot/smoke.ps1" -TestDatabase $db
        return
    }
    $a = Get-SessionToken demo.customer
    $catalog = @(Test-Api GET books 200 $a)
    Assert-Equal $catalog.Count 24
    Assert-Equal @($catalog.category | Sort-Object -Unique).Count 8
    Test-Api POST auth/register 201 $null @{username='customer2';phone='0901234567';password=$conf.DemoPassword}
    $second = Test-Api POST auth/login 200 $null @{account='customer2';password=$conf.DemoPassword}
    $b = $second.accessToken
    $legacy = "carts/$($second.userId)"
    Test-Api GET $legacy 403 $a
    Test-Api POST "$legacy/items" 403 $a @{bookId=1;quantity=1}
    Test-Api POST "$legacy/items" 400 $b @{bookId=1;quantity=0}
    Test-Api POST "$legacy/items" 204 $b @{bookId=1;quantity=1}
    Test-Api PUT "$legacy/items/1" 403 $a @{quantity=2}
    Test-Api PUT "$legacy/items/1" 204 $b @{quantity=2}
    Test-Api DELETE "$legacy/items" 403 $a
    Assert-Equal (Test-Api GET $legacy 200 $b).quantity 2
    Assert-Equal (Test-Api GET cart 200 $b).quantity 2
    Test-Api DELETE "$legacy/items/1" 204 $b
    Test-Api DELETE "$legacy/items" 204 $b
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
    $staff = Get-SessionToken demo.staff
    Test-Api GET staff/books 403 $a
    Test-Api GET staff/orders 403 $b
    Test-Api POST staff/books/1/stock 403 $a @{delta=1;reason='no'}
    $orders = Test-Api GET staff/orders 200 $staff
    Assert-Equal $orders[0].order.id $purchase.id
    $change = "staff/orders/$($purchase.id)/status"
    Test-Api POST $change 403 $a @{from='Pending';to='Confirmed'}
    Test-Api POST $change 400 $staff @{from='Pending';to='Completed'}
    Test-Api POST $change 204 $staff @{from='Pending';to='Confirmed'}
    Test-Api POST $change 409 $staff @{from='Pending';to='Confirmed'}
    Test-Api POST "orders/$($purchase.id)/cancel" 409 $loser
    Test-Api POST $change 204 $staff @{from='Confirmed';to='Shipping'}
    Test-Api POST $change 400 $staff @{from='Shipping';to='Cancelled';reason='late'}
    Test-Api POST $change 204 $staff @{from='Shipping';to='Completed'}
    Assert-Equal (Test-Api GET books/2 200 $a).stockQuantity ($other.stockQuantity-2)
    $processed = (Test-Api GET staff/orders 200 $staff)[0]
    Assert-Equal $processed.order.status Completed
    Assert-Equal $processed.history.Count 4
    Assert-Equal $processed.processedBy demo.staff
    Assert-Equal (Test-Api GET orders 200 $loser).status Completed

    $cat = @(Test-Api GET staff/categories 200 $staff)[0].id
    $edit = @{title='New title';author='Author';price=45000;categoryId=$cat;isActive=$true}
    $edit.price = 10000.49
    Test-Api POST staff/books 400 $staff $edit
    $edit.price = 45000
    $newId = Test-Api POST staff/books 200 $staff $edit
    function Get-TestBook { Test-Api GET staff/books 200 $staff | Where-Object id -eq $newId }
    $edit.revision = (Get-TestBook).revision
    $edit.title = 'Edited'
    Test-Api PUT "staff/books/$newId" 200 $staff $edit | Out-Null
    Test-Api PUT "staff/books/$newId" 409 $staff $edit
    Assert-Equal (Test-Api GET "books/$newId" 200 $a).title Edited
    $stock = "staff/books/$newId/stock"
    $adjust = @{delta=6;reason='Inbound';revision=(Get-TestBook).revision}
    Test-Api POST $stock 204 $staff $adjust
    Test-Api POST $stock 409 $staff $adjust
    $adjust.revision = (Get-TestBook).revision
    $adjust.delta = -7
    Test-Api POST $stock 409 $staff $adjust
    $adjust.delta = -1
    $adjust.reason = 'Damaged'
    Test-Api POST $stock 204 $staff $adjust
    Assert-Equal (Get-TestBook).stockQuantity 5
    $summary = Test-Api GET staff/overview 200 $staff
    Assert-Equal $summary.titles 25
    if ($summary.lowStock -lt 1) { throw 'Low stock missing' }
    Test-Api POST "cart/$newId" 204 $a @{quantity=3}
    $payload.items = @(@{bookId=$newId;quantity=3;unitPrice=45000})
    $cancelId = Test-Api POST orders 201 $a $payload
    $path = "staff/orders/$cancelId/status"
    Test-Api POST $path 204 $staff @{from='Pending';to='Confirmed'}
    Test-Api POST $path 400 $staff @{from='Confirmed';to='Cancelled'}
    $cancel = @{from='Confirmed';to='Cancelled';reason='Customer request'}
    $one = Send-Api POST $path $staff $cancel
    $two = Send-Api POST $path $staff $cancel
    Assert-Equal ((@([int]$one.Result.StatusCode,[int]$two.Result.StatusCode) | Sort-Object) -join ',') '204,409'
    Assert-Equal (Get-TestBook).stockQuantity 5
    $logs = Test-Api GET "staff/movements?bookId=$newId" 200 $staff
    Assert-Equal $logs.Count 4
    Assert-Equal $logs[0].remaining 5
    Assert-Equal $logs[0].staff demo.staff
    Assert-Equal $logs[0].orderId $cancelId
    $edit.isActive = $false
    $edit.revision = (Get-TestBook).revision
    Test-Api PUT "staff/books/$newId" 200 $staff $edit | Out-Null
    Test-Api GET "books/$newId" 404 $a
    Test-Api POST "cart/$newId" 404 $a @{quantity=1}
    $edit.isActive = $true
    $edit.revision = (Get-TestBook).revision
    Test-Api PUT "staff/books/$newId" 200 $staff $edit | Out-Null
    Assert-Equal (Test-Api GET "books/$newId" 200 $a).stockQuantity 5
    if ($WithWpf) {
        $env:LIBERO_TEST_SESSION = $staff
        try {
            dotnet run --project tests/WpfSmoke --no-restore -- --staff-api
            if ($LASTEXITCODE) { throw 'Staff WPF integration failed' }
        } finally {
            Remove-Item Env:LIBERO_TEST_SESSION
        }
    }

    # Race a customer cancellation against staff confirmation. One actor must win.
    Test-Api POST "cart/$newId" 204 $a @{quantity=3}
    $raceId = Test-Api POST orders 201 $a $payload
    $customerRequest = Send-Api POST "orders/$raceId/cancel" $a
    $staffRequest = Send-Api POST "staff/orders/$raceId/status" $staff @{from='Pending';to='Confirmed'}
    Assert-Equal ((@([int]$customerRequest.Result.StatusCode,[int]$staffRequest.Result.StatusCode) | Sort-Object) -join ',') '204,409'
    $expectedStatus = if ($customerRequest.Result.IsSuccessStatusCode) { 'Cancelled' } else { 'Confirmed' }
    $expectedStock = if ($expectedStatus -eq 'Cancelled') { 5 } else { 2 }
    Assert-Equal (Test-Api GET "orders/$raceId" 200 $a).status $expectedStatus
    Assert-Equal (Get-TestBook).stockQuantity $expectedStock
    $admin = Get-SessionToken demo.admin
    $newStaff = @{username='newemployee';fullName='Test Employee';phone='0902345678';password=$conf.DemoPassword}
    Test-Api POST users/staff 403 $staff $newStaff
    $employeeId = Test-Api POST users/staff 200 $admin $newStaff
    Test-Api POST users/staff 409 $admin $newStaff
    function Get-Employee { Test-Api GET users 200 $admin | Where-Object id -eq $employeeId }
    $employee = Get-Employee
    Assert-Equal $employee.roleName Staff
    if ($employee.PSObject.Properties.Name -contains 'passwordHash') { throw 'Credential returned' }
    $oldToken = Get-SessionToken newemployee
    $path = "users/$employeeId/access"
    $access = @{roleName='Staff';isActive=$false;accessVersion=$employee.accessVersion}
    Test-Api PUT $path 403 $a $access
    $me = Test-Api GET users 200 $admin | Where-Object username -eq demo.admin
    Test-Api PUT "users/$($me.id)/access" 409 $admin $access
    Test-Api PUT $path 204 $admin $access
    Test-Api PUT $path 409 $admin $access
    Test-Api POST auth/login 401 $null @{account='newemployee';password=$conf.DemoPassword}
    $access.isActive = $true
    $access.accessVersion = (Get-Employee).accessVersion
    Test-Api PUT $path 204 $admin $access
    Test-Api GET staff/books 401 $oldToken
    $oldToken = Get-SessionToken newemployee
    $access.roleName = 'Customer'
    $access.accessVersion = (Get-Employee).accessVersion
    Test-Api PUT $path 204 $admin $access
    Test-Api GET staff/books 401 $oldToken
    Test-Api GET staff/books 403 (Get-SessionToken newemployee)
    Test-Api GET admin/catalog 403 $staff
    Test-Api GET admin/reports 403 $a
    Test-Api GET admin/reports 403 $staff
    Test-Api GET 'admin/reports?from=2024-01-01&to=2025-12-31' 400 $admin
    $base = 'admin/catalog'
    Test-Api POST "$base/categories" 204 $admin @{name='Business'}
    Test-Api POST "$base/categories" 409 $admin @{name='business'}
    Test-Api POST "$base/genres" 204 $admin @{name='Essay'}
    Test-Api POST "$base/genres" 204 $admin @{name='History'}
    $config = Test-Api GET $base 200 $admin
    $category = ($config.categories | Where-Object name -eq Business).id
    $genre = ($config.genres | Where-Object name -eq Essay).id
    Test-Api PUT "$base/genres/$genre" 204 $admin @{name='Essays';previousName='Essay'}
    $editBook = @{categoryId=$category;genreIds=@($config.genres.id);revision=(Get-TestBook).revision}
    Test-Api PUT "$base/books/$newId/classification" 204 $admin $editBook
    Test-Api PUT "$base/books/$newId/classification" 409 $admin $editBook
    $classified = (Test-Api GET $base 200 $admin).books | Where-Object id -eq $newId
    Assert-Equal $classified.genreIds.Count 2
    $publicBook = Test-Api GET "books/$newId" 200 $a
    Assert-Equal $publicBook.category Business
    Assert-Equal $publicBook.genres.Count 2
    Test-Api DELETE "$base/categories/${category}?name=Business" 409 $admin
    Test-Api DELETE "$base/genres/${genre}?name=Essays" 409 $admin
    $editBook.revision = $classified.revision
    $editBook.genreIds = @()
    $editBook.categoryId = $cat
    Test-Api PUT "$base/books/$newId/classification" 204 $admin $editBook
    Test-Api DELETE "$base/categories/${category}?name=Business" 204 $admin
    Test-Api DELETE "$base/genres/${genre}?name=Essays" 204 $admin
    $day = [DateTime]::UtcNow.AddHours(7).ToString('yyyy-MM-dd')
    $report = Test-Api GET "admin/reports?from=$day&to=$day" 200 $admin
    Assert-Equal $report.completed 1
    Assert-Equal $report.revenue $purchase.totalPrice
    Assert-Equal $report.trend[0].sales 1
    Assert-Equal $report.products[0].units 2
    Assert-Equal $report.byStaff[0].revenue $purchase.totalPrice
    Assert-Equal $report.stock.Count 8
    Assert-Equal ($report.stock | Measure-Object titles -Sum).Sum 25
    Assert-Equal $report.created 4
    Assert-Equal $report.cancelled $(if ($expectedStatus -eq 'Cancelled') { 3 } else { 2 })
    if (!$report.recent.Count) { throw 'Missing audit' }
    $empty = Test-Api GET 'admin/reports?from=2000-02-01&to=2000-02-29' 200 $admin
    Assert-Equal $empty.trend.Count 29
    Assert-Equal $empty.revenue 0
    if ($WithWpf) {
        $env:LIBERO_TEST_SESSION = $admin
        try {
            dotnet run --project tests/WpfSmoke --no-restore -- --admin-api
            if ($LASTEXITCODE) { throw 'Admin WPF integration failed' }
        } finally {
            Remove-Item Env:LIBERO_TEST_SESSION
        }
    }
    # Two failed attempts, a partial return, and two concurrent warehouse receipts.
    Test-Api DELETE cart 204 $a
    $before = Test-Api GET books/1 200 $a
    Test-Api POST cart/1 204 $a @{quantity=2}
    $payload.items = @(@{bookId=1;quantity=2;unitPrice=$before.price})
    $returnId = Test-Api POST orders 201 $a $payload
    $change = "staff/orders/$returnId/status"
    function Get-EventId {
        $row = Test-Api GET staff/orders 200 $staff | Where-Object { $_.order.id -eq $returnId }
        return $row.history[-1].id
    }
    Test-Api POST $change 204 $staff @{from='Pending';to='Confirmed'}
    Test-Api POST $change 204 $staff @{from='Confirmed';to='Shipping'}
    $first = Get-EventId
    Test-Api POST $change 400 $staff @{from='Shipping';to='DeliveryFailed'}
    Test-Api POST $change 204 $staff @{from='Shipping';to='DeliveryFailed';reason='try again';eventId=$first}
    Test-Api POST $change 204 $staff @{from='DeliveryFailed';to='Shipping';eventId=(Get-EventId)}
    Test-Api POST $change 409 $staff @{from='Shipping';to='Completed';eventId=$first}
    Test-Api POST $change 204 $staff @{from='Shipping';to='DeliveryFailed';reason='refused';eventId=(Get-EventId)}
    Test-Api POST $change 204 $staff @{from='DeliveryFailed';to='Returning';eventId=(Get-EventId)}
    Assert-Equal (Test-Api GET books/1 200 $a).stockQuantity ($before.stockQuantity-2)
    $receipt = @{from='Returning';to='Returned';eventId=(Get-EventId);sellable=@{'1'=3}}
    Test-Api POST $change 400 $staff $receipt
    $receipt.sellable = @{'1'=1}
    Test-Api POST $change 400 $staff $receipt
    $receipt.reason = 'one damaged'
    Test-Api POST $change 403 $a $receipt
    $one = Send-Api POST $change $staff $receipt
    $two = Send-Api POST $change $staff $receipt
    Assert-Equal ((@([int]$one.Result.StatusCode,[int]$two.Result.StatusCode) | Sort-Object) -join ',') '204,409'
    Assert-Equal (Test-Api GET books/1 200 $a).stockQuantity ($before.stockQuantity-1)
    $returned = Test-Api GET "orders/$returnId" 200 $a
    Assert-Equal $returned.history.Count 8
    Assert-Equal $returned.history[-1].status Returned
    Assert-Equal $returned.history[-1].reason $null
    $after = Test-Api GET "admin/reports?from=$day&to=$day" 200 $admin
    Assert-Equal $after.revenue $report.revenue
    Assert-Equal $after.returned 1
    Assert-Equal $after.completed 1

    # A fully damaged delivery must close without adding a single sellable book.
    Test-Api POST cart/1 204 $a @{quantity=1}
    $payload.items[0].quantity = 1
    $returnId = Test-Api POST orders 201 $a $payload
    $change = "staff/orders/$returnId/status"
    Test-Api POST $change 204 $staff @{from='Pending';to='Confirmed'}
    Test-Api POST $change 204 $staff @{from='Confirmed';to='Shipping'}
    Test-Api POST $change 204 $staff @{from='Shipping';to='DeliveryFailed';reason='damaged'}
    Test-Api POST $change 204 $staff @{from='DeliveryFailed';to='Returning';eventId=(Get-EventId)}
    $receipt.eventId = Get-EventId
    $receipt.sellable = @{'1'=0}
    Test-Api POST $change 204 $staff $receipt
    Assert-Equal (Test-Api GET books/1 200 $a).stockQuantity ($before.stockQuantity-2)
    $log = Test-Api GET staff/movements 200 $staff | Where-Object { $_.orderId -eq $returnId }
    Assert-Equal $log[0].change 0
    Assert-Equal $log[0].remaining ($before.stockQuantity-2)
    $after = Test-Api GET "admin/reports?from=$day&to=$day" 200 $admin
    Assert-Equal $after.returned 2
    Assert-Equal $after.revenue $report.revenue

    # Fixed UTC timestamps straddling midnight in Vietnam, on the isolated test database only.
    $null = Invoke-TestSql 'UPDATE "OrderEvents" SET "CreatedAt" = ''2024-01-31 17:00:00+00'' WHERE "Status" = ''Completed'''
    $feb = Test-Api GET 'admin/reports?from=2024-02-01&to=2024-02-01' 200 $admin
    Assert-Equal $feb.revenue $purchase.totalPrice
    $null = Invoke-TestSql 'UPDATE "OrderEvents" SET "CreatedAt" = ''2024-01-31 16:59:59+00'' WHERE "Status" = ''Completed'''
    $jan = Test-Api GET 'admin/reports?from=2024-02-01&to=2024-02-01' 200 $admin
    Assert-Equal $jan.revenue 0
    Assert-Equal $jan.priorRevenue $purchase.totalPrice
    Test-Api GET notifications 401
    $inbox = Test-Api GET notifications 200 $a
    if ($inbox.unread -lt 1) { throw 'Missing order notification' }
    $noticeId = $inbox.items[0].id
    Test-Api PUT "notifications/$noticeId/read" 404 $b
    Test-Api PUT "notifications/$noticeId/read" 204 $a
    Assert-Equal (Test-Api GET notifications 200 $a).unread ($inbox.unread - 1)
    Test-Api PUT "notifications/read-through/$noticeId" 204 $a
    Assert-Equal (Test-Api GET notifications 200 $a).unread 0
    if (!(Test-Api GET notifications 200 $staff).items.Where({$_.type -eq 'order'})) { throw 'No staff notice' }
    if (!(Test-Api GET notifications 200 $admin).items.Where({$_.type -eq 'stock'})) { throw 'No stock warning' }
    if (!(Test-Api GET notifications 200 $admin).items.Where({$_.type -eq 'account'})) { throw 'No access notice' }
    Write-Host 'Shopping integration tests passed'
} finally {
    $client.Dispose()
    if ($api -and !$api.HasExited) { $api.Kill(); $api.WaitForExit() }
    docker compose exec -T db dropdb -U libero $db
}
