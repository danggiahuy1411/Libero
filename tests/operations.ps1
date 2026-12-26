Test-Api GET operations/suppliers 403 $a
$s = @{ name='Distributor';contact='test@example.test' }
Test-Api PUT operations/suppliers 403 $staff $s
$sid = Test-Api PUT operations/suppliers 200 $admin $s
$r = @{supplierId=$sid;number='INV-12';lines=@(@{bookId=1;quantity=4;cost=20000;openingCost=20000},@{bookId=2;quantity=4;cost=10000;openingCost=10000})}
Test-Api POST operations/receipts 403 $a $r
Test-Api POST operations/receipts 200 $staff $r
Test-Api POST operations/receipts 409 $staff $r
Assert-Equal (Test-Api GET operations/receipts 200 $staff).total 120000
Assert-Equal (Test-Api GET operations/stock?q=1 200 $staff).cost 20000
Test-Api GET operations/audit 403 $staff
$events = @(Test-Api GET operations/audit 200 $admin)
if (!($events | Where-Object { $_.action -like '*receipts*' -and $_.status -eq 200 })) { throw 'Missing receipt audit' }
$s.id=$sid
$s.active=$false
Test-Api PUT operations/suppliers 200 $admin $s
$r.number='INV-13'
Test-Api POST operations/receipts 409 $staff $r
$one = Test-Api GET books/1 200 $a
$two = Test-Api GET books/2 200 $a
Assert-Equal $one.stockQuantity ($before+4)
$offer.code='TITLE12'
$offer.bookId=1
Test-Api PUT commerce/offers 204 $admin $offer
Test-Api POST cart/2 204 $a @{quantity=1}
Test-Api GET orders/quote?coupon=TITLE12 409 $a
Test-Api POST cart/1 204 $a @{quantity=2}
$q = Test-Api GET orders/quote?coupon=TITLE12 200 $a
Assert-Equal $q.discount ([Math]::Floor($one.price*2/10))
$offer.categoryId=$two.categoryId
Test-Api PUT commerce/offers 400 $admin $offer
$offer.Remove('bookId')
$offer.code='CAT12'
Test-Api PUT commerce/offers 204 $admin $offer
$basePrice=$two.price
if ($one.categoryId -eq $two.categoryId) { $basePrice += 2*$one.price }
Assert-Equal (Test-Api GET orders/quote?coupon=CAT12 200 $a).discount ([math]::Floor($basePrice/10))
$payload.online=$false
$payload.expectedTotal=$q.total
$payload.coupon='TITLE12'
$payload.items=@(@{bookId=1;quantity=2;unitPrice=$one.price},@{bookId=2;quantity=1;unitPrice=$two.price})
$id=Test-Api POST orders 201 $a $payload
$path="commerce/orders/$id"
Test-Api GET "$path/bill" 404 $a
$step='Pending'
foreach ($target in 'Confirmed','Shipping','Completed') {
    Test-Api POST "staff/orders/$id/status" 204 $staff @{from=$step;to=$target}
    $step=$target
}
Test-Api GET "$path/bill" 404 $b
$bill = Test-Api GET "$path/bill" 200 $a
Assert-Equal $bill.lines[0].discount $q.discount
$range = 'from='+[datetime]::UtcNow.AddHours(7).AddDays(-1).ToString('yyyy-MM-dd')+'&to='+[datetime]::UtcNow.AddHours(7).ToString('yyyy-MM-dd')
Test-Api GET "operations/margin?$range" 403 $staff
$m = Test-Api GET "operations/margin?$range" 200 $admin
Assert-Equal $m.cost 50000
$part=@{action='Return';note='test';quantities=@{'1'=3}}
Test-Api POST $path 400 $a $part
$part.quantities['1']=1
Test-Api POST $path 204 $a $part
Test-Api POST $path 204 $staff @{action='Good';note='received'}
Test-Api POST $path 204 $admin $refund
$amount=[math]::Floor($one.price-$q.discount/2)
Assert-Equal (Test-Api GET "$path/bill" 200 $a).refunded $amount
Assert-Equal (Test-Api GET books/1 200 $a).stockQuantity ($one.stockQuantity-1)
Assert-Equal (Test-Api GET books/2 200 $a).stockQuantity ($two.stockQuantity-1)
$m2 = Test-Api GET "operations/margin?$range" 200 $admin
Assert-Equal $m2.cost 30000
Assert-Equal $m2.sales ($m.sales-$amount)
Test-Api GET "admin/reports?$range" 200 $admin | Out-Null
$page = @(Test-Api GET 'books?limit=3' 200 $a)
Assert-Equal $page.Count 3
$nextPage = @(Test-Api GET "books?limit=3&before=$($page[-1].id)" 200 $a)
Assert-Equal ($nextPage[0].id -lt $page[-1].id) $true
$s.active=$true
Test-Api PUT operations/suppliers 200 $admin $s
Test-Api POST cart/1 204 $a @{quantity=1}
$payload.Remove('coupon')
$payload.expectedTotal=$one.price
$payload.items=@(@{bookId=1;quantity=1;unitPrice=$one.price})
$cancel=Test-Api POST orders 201 $a $payload
$r.lines=@(@{bookId=1;quantity=5;cost=30000})
Test-Api POST operations/receipts 200 $staff $r
Test-Api POST "orders/$cancel/cancel" 204 $a
$end=Test-Api GET operations/stock?q=1 200 $admin
Assert-Equal $end.stock ($one.stockQuantity+4)
$expected=(($one.stockQuantity-1)*20000+150000)/$end.stock
if ([math]::Abs($expected-$end.cost) -gt 0.001) { throw 'Weighted cost after cancellation' }
Write-Host 'PASS operations'
