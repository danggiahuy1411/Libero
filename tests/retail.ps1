$admin=Get-SessionToken demo.admin
$staff=Get-SessionToken demo.staff
$buyer=Get-SessionToken demo.customer
$staffId=(Test-Api GET retail/access 200 $staff).id
Test-Api GET register/shifts 403 $buyer
Test-Api POST register/open 403 $staff @{amount=50000}
Test-Api GET finance/debts 403 $staff
Test-Api GET retail/export 403 $staff
Test-Api PUT "finance/staff/$staffId" 204 $admin 16
Test-Api GET staff/orders 403 $staff
Test-Api GET operations/receipts 403 $staff
Test-Api GET retail/restock 403 $staff
Test-Api PUT "finance/staff/$staffId" 204 $admin 63
$shift=Test-Api POST register/open 200 $staff @{amount=50000}
Test-Api POST register/open 409 $staff @{amount=50000}
Test-Api PUT "finance/staff/$staffId" 409 $admin 15
$category=(Test-Api GET books/1 200 $buyer).categoryId
$row=@{isbn='0-306-40615-2';title='Retail';author='Libero';categoryId=$category;price=40000;quantity=4;unitCost=15000}
$batch=@{commit=$false;rows=@($row,$row)}
Assert-Equal (Test-Api POST retail/import 200 $staff $batch).errors.Count 1
$batch.rows=@($row)
Assert-Equal (Test-Api POST retail/import 200 $staff $batch).count 1
Assert-Equal @(Test-Api GET 'register/books?q=9780306406157' 200 $staff).Count 0
$batch.commit=$true
Assert-Equal (Test-Api POST retail/import 200 $staff $batch).count 1
Assert-Equal (Test-Api POST retail/import 200 $staff $batch).count 0
$book=Test-Api GET 'register/books?q=9780306406157' 200 $staff
Assert-Equal $book.title Retail
Assert-Equal @(Test-Api GET retail/export 200 $staff).Count 25
$req=@{token=[guid]::NewGuid();shiftId=$shift.id;cash=5000;items=@(@{bookId=$book.id;quantity=2;unitPrice=40000})}
Test-Api POST register/sell 409 $staff $req
$req.cash=100000
$req.items[0].unitPrice=1000
Test-Api POST register/sell 409 $staff $req
$req.items[0].unitPrice=40000
$sale=Test-Api POST register/sell 200 $staff $req
Assert-Equal $sale.change 20000
Assert-Equal (Test-Api POST register/sell 200 $staff $req).id $sale.id
Assert-Equal (Test-Api GET "books/$($book.id)" 200 $buyer).stockQuantity 2
Test-Api GET "commerce/orders/$($sale.id)/bill" 404 $buyer
Assert-Equal (Test-Api GET "commerce/orders/$($sale.id)/bill" 200 $staff).total 80000
Assert-Equal (Test-Api GET "register/$($shift.id)/sales" 200 $staff).change 20000
Assert-Equal (Test-Api GET "commerce/orders/$($sale.id)/bill" 200 $staff).cashTendered 100000
Test-Api GET staff/orders 200 $staff | Out-Null
$low=Test-Api GET retail/restock 200 $staff | Where-Object id -eq $book.id
Assert-Equal $low.sold 2
Assert-Equal $low.suggested 4
Test-Api POST "register/$($shift.id)/close" 409 $staff @{amount=129000}
$closed=Test-Api POST "register/$($shift.id)/close" 200 $staff @{amount=130000}
Assert-Equal $closed.sales 80000
$req.token=[guid]::NewGuid()
Test-Api POST register/sell 409 $staff $req
$supplier=Test-Api PUT operations/suppliers 200 $admin @{name='Vendor';contact='Test'}
$receipt=Test-Api POST operations/receipts 200 $staff @{supplierId=$supplier;number='A13';lines=@(@{bookId=$book.id;cost=25000;quantity=4})}
$m=@{token=[guid]::NewGuid();kind='Supplier';amount=50000;note='part';receiptId=$receipt}
$paid=Test-Api POST finance/entries 200 $admin $m
Assert-Equal (Test-Api POST finance/entries 200 $admin $m) $paid
$m.token=[guid]::NewGuid()
$m.amount=50001
Test-Api POST finance/entries 409 $admin $m
Assert-Equal (Test-Api GET finance/debts 200 $admin).due 50000
foreach($kind in 'Income','Expense','Tax') {
    Test-Api POST finance/entries 200 $admin @{token=[guid]::NewGuid();kind=$kind;amount=1000;note='test'} | Out-Null
}
$day=[datetime]::UtcNow.AddHours(7).ToString('yyyy-MM-dd')
$result=Test-Api GET "finance/statement?from=$day&to=$day" 200 $admin
Assert-Equal $result.net 49000
Assert-Equal $result.settlements 50000
$adminShift=Test-Api POST register/open 200 $admin @{amount=0}
$req.shiftId=$adminShift.id
$req.token=[guid]::NewGuid()
$pending=@(1..6 | ForEach-Object { Send-Api POST register/sell $admin $req })
$ids=foreach($task in $pending) {
    $res=$task.GetAwaiter().GetResult()
    Assert-Equal ([int]$res.StatusCode) 200
    ($res.Content.ReadAsStringAsync().Result | ConvertFrom-Json).id
}
Assert-Equal @($ids | Sort-Object -Unique).Count 1
Assert-Equal (Test-Api GET "books/$($book.id)" 200 $buyer).stockQuantity 4
Test-Api PUT "finance/staff/$staffId" 204 $admin 16
Test-Api GET "commerce/orders/$($ids[0])/bill" 404 $staff
Test-Api GET "commerce/orders/$($sale.id)/bill" 200 $staff | Out-Null
Assert-Equal (Test-Api POST "register/$($adminShift.id)/close" 200 $admin @{amount=80000}).sales 80000
$payments=@(1..2 | ForEach-Object {
    Send-Api POST finance/entries $admin @{token=[guid]::NewGuid();kind='Supplier';amount=50000;note="settle $_";receiptId=$receipt}
})
$results=@($payments | ForEach-Object { [int]$_.GetAwaiter().GetResult().StatusCode } | Sort-Object)
Assert-Equal ($results -join ',') '200,409'
Assert-Equal (Test-Api GET finance/debts 200 $admin).due 0
$after=Test-Api GET "finance/statement?from=$day&to=$day" 200 $admin
Assert-Equal $after.settlements 100000
$account='retailmember'
Test-Api POST auth/register 201 $null @{username=$account;phone='0901122233';password=$conf.DemoPassword}
$member=Get-SessionToken $account
$memberShift=Test-Api POST register/open 200 $staff @{amount=0}
$req.shiftId=$memberShift.id
$req.token=[guid]::NewGuid()
$req.phone='0901122233'
$linked=Test-Api POST register/sell 200 $staff $req
Assert-Equal (Test-Api GET orders 200 $member).id $linked.id
Assert-Equal (Test-Api GET orders/quote 200 $member).points 8
Test-Api GET "orders/$($linked.id)" 404 $buyer
Assert-Equal (Test-Api POST "register/$($memberShift.id)/close" 200 $staff @{amount=79000;note='counted shortage'}).counted 79000
Write-Host 'PASS concurrent supplier settlement and member counter sale'
Write-Host 'PASS retail'
& "$PSScriptRoot/stability.ps1"
