if ($db -notmatch '^shoptest_[a-f0-9]{32}$' -or $api.HasExited) { throw 'Missing test environment' }
$null = Invoke-TestSql @'
INSERT INTO "Books" ("Revision","Title","Author","Price","CategoryId","StockQuantity","CreatedAt","IsActive")
SELECT gen_random_uuid(),'Book '||n,'Author',55000, b."CategoryId",10,now(),true
FROM generate_series(1,20000) n CROSS JOIN (SELECT "CategoryId" FROM "Books" LIMIT 1) b;
ANALYZE "Books";
'@
$token=Get-SessionToken demo.customer
$first=Test-Api GET 'books/search?home=true' 200 $token
Assert-Equal $first.books.Count 10
$search=Test-Api GET 'books/search?q=book%2019999&field=1' 200 $token
Assert-Equal $search.books[0].title 'Book 19999'
$all=Test-Api GET 'books/search?q=Author&available=true&sort=2&price=1&page=100' 200 $token
Assert-Equal $all.books.Count 12
$top=Test-Api GET 'books/search?sort=1' 200 $token
Assert-Equal $top.total 0
$null=Invoke-TestSql ('UPDATE "Books" SET "Title"=''Đường về'' WHERE "Id"=1')
$match=Test-Api GET 'books/search?q=duong%20ve' 200 $token
Assert-Equal $match.books[0].id 1
$count=0
$cursor=[int]::MaxValue
$times=@()
do {
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $response=(Send-Api GET "books?limit=240&before=$cursor" $token).Result
    $clock.Stop()
    Assert-Equal ([int]$response.StatusCode) 200
    $rows=@($response.Content.ReadAsStringAsync().Result | ConvertFrom-Json)
    foreach ($row in $rows) {
        if ($row.id -ge $cursor) { throw 'Non-descending or duplicate book' }
        $cursor=$row.id
    }
    $count += $rows.Count
    $times += $clock.ElapsedMilliseconds
} while ($rows.Count -eq 240)
Assert-Equal $count 20024
$p95=($times | Sort-Object)[[math]::Ceiling(0.95*$times.Count)-1]
Write-Host "PASS $count titles, $($times.Count) pages, HTTP p95 ${p95}ms, first $($times[0])ms"
