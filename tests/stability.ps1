if ($db -notmatch '^shoptest_[a-f0-9]{32}$' -or $api.HasExited) { throw 'Missing test environment' }
Test-Api GET admin/members 403 $staff
Test-Api GET admin/members 403 $member
Test-Api GET finance/report 403 $staff
$person=Test-Api GET admin/members?q=retailmember 200 $admin
Assert-Equal $person.phone '0901122233'
$path="admin/members/$($person.id)"
$history=Test-Api GET "$path/history" 200 $admin
Assert-Equal $history.points 8
Assert-Equal $history.paid 80000
Assert-Equal $history.orders[0].method Cash
$edit=@{name='Nguyễn Minh';phone='0901122234';previousName=$person.name;previousPhone=$person.phone;version=$person.version}
Test-Api PUT $path 403 $staff $edit
Test-Api PUT $path 204 $admin $edit
Test-Api PUT $path 409 $admin $edit
Assert-Equal (Test-Api GET admin/members?q=nguyen 200 $admin | Where-Object id -eq $person.id).phone $edit.phone
Test-Api POST register/member 409 $staff '0901122233'
Assert-Equal (Test-Api POST register/member 200 $staff $edit.phone).id $person.id

# Six independent tills sell one common title with only two units left.
$terminals=[Collections.Generic.List[hashtable]]::new()
foreach($n in 1..6) {
    $username="till$n"
    $operator=Test-Api POST users/staff 200 $admin @{username=$username;fullName="Test $n";phone="090512222$n";password=$conf.DemoPassword}
    Test-Api PUT "finance/staff/$operator" 204 $admin 16
    $token=Get-SessionToken $username
    $open=Test-Api POST register/open 200 $token @{amount=0}
    $terminals.Add(@{auth=$token;shift=$open.id;sales=0})
}
function Submit-Sales($group,$common) {
    foreach ($till in $group) {
        $key=if ($common) { $common } else { [guid]::NewGuid() }
        $data=@{token=$key;shiftId=$till.shift;cash=50000;items=@(@{bookId=$book.id;quantity=1;unitPrice=40000})}
        $till.pending=Send-Api POST register/sell $till.auth $data
    }
    foreach ($till in $group) {
        $status=[int]$till.pending.GetAwaiter().GetResult().StatusCode
        if ($status -notin 200,409) {throw "Unexpected till status $status"}
        if ($status -eq 200) { $till.sales+=40000 }
        $status
    }
}
Assert-Equal (Test-Api GET "books/$($book.id)" 200 $buyer).stockQuantity 2
$bad=@{token=[guid]::NewGuid();shiftId=$terminals[0].shift;phone=$edit.phone;memberId=999999;cash=50000;items=@(@{bookId=$book.id;quantity=1;unitPrice=40000})}
Test-Api POST register/sell 409 $terminals[0].auth $bad
$statuses=@(Submit-Sales $terminals ([guid]::NewGuid()))
Assert-Equal @($statuses | Where-Object {$_ -eq 200}).Count 1
$statuses=@(Submit-Sales $terminals $null)
Assert-Equal @($statuses | Where-Object {$_ -eq 200}).Count 1
Assert-Equal (Test-Api GET "books/$($book.id)" 200 $buyer).stockQuantity 0
foreach($till in $terminals) {
    $amount=[int]$till.sales
    $done=Test-Api POST "register/$($till.shift)/close" 200 $till.auth @{amount=$amount}
    Assert-Equal $done.sales $amount
}
$range="from=$day&to=$day"
$report=Test-Api GET "finance/report?$range" 200 $admin
Assert-Equal $report.shifts.Count 9
Assert-Equal $report.debts[0].due 0
Assert-Equal $report.issues.Count 1
Assert-Equal $report.issues[0].id $memberShift.id
Assert-Equal $report.issues[0].actual 79000
Assert-Equal $report.statement.net (Test-Api GET "finance/statement?$range" 200 $admin).net
Assert-Equal $report.statement.margin.sales 320000
Assert-Equal $report.statement.settlements 100000
Write-Host 'PASS members, six concurrent tills and reconciliation'
# Restore the healthy fixture without touching application data or the normal backup rotation.
$restore='shoptest_'+[guid]::NewGuid().ToString('N')
docker compose exec -T db createdb -U libero $restore
if ($LASTEXITCODE) { throw 'Cannot create recovery database' }
try {
    docker compose exec -T db sh -ec 'pg_dump -U libero -Fc "$1" | pg_restore --exit-on-error -U libero -d "$2"' sh $db $restore
    if ($LASTEXITCODE) { throw 'Retail restore failed' }
    $check=@"
SELECT (SELECT count(*) FROM "Shifts")=9
   AND (SELECT sum("Sales") FROM "Shifts")=320000
   AND (SELECT sum("TotalPrice") FROM "Orders" WHERE "PaymentMethod"='Cash')=320000
   AND (SELECT sum("Amount") FROM "Money" WHERE "Kind"='Supplier')=100000
   AND (SELECT "StockQuantity" FROM "Books" WHERE "Id"=$($book.id))=0
   AND (SELECT count(*) FROM "Users" WHERE "Phone"='0901122234')=1;
"@
    $restored=$check | docker compose exec -T db psql -U libero -d $restore -At -v ON_ERROR_STOP=1
    Assert-Equal $restored 't'
    Write-Host 'PASS isolated restore of customers, shifts, counter sales, supplier payments and stock'
}
finally { docker compose exec -T db dropdb -U libero $restore }
# Only the disposable fixture is modified to verify alarm detection.
$null=Invoke-TestSql ('UPDATE "Books" SET "StockQuantity"=1 WHERE "Id"={0}; UPDATE "Shifts" SET "Sales"="Sales"+1 WHERE "Id"={1};' -f $book.id,$shift.id)
$issues=(Test-Api GET "finance/report?$range" 200 $admin).issues
Assert-Equal @($issues | Where-Object area -eq 'Tồn kho').Count 1
Assert-Equal @($issues | Where-Object area -eq 'Doanh số ca').Count 1
Write-Host 'PASS intentional stock and till mismatch detection'
