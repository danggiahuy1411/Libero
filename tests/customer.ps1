# Called inside the disposable shop database by shopping-tests.ps1.
$mail = 'http://127.0.0.1:18025/api/v1'
$email = "$db@example.test"
function Read-Letter([string]$subject) {
    for ($i=0; $i -lt 50; $i++) {
        $message = (Invoke-RestMethod "$mail/messages").messages |
            Where-Object { $_.To[0].Address -eq $email -and $_.Subject.Contains($subject) } | Select-Object -First 1
        if ($message) { return (Invoke-RestMethod "$mail/message/$($message.ID)").Text }
        Start-Sleep -Milliseconds 500
    }
    throw "No mail for $subject"
}
function Read-Code($subject) {
    $body = Read-Letter $subject
    if ($body -notmatch '[0-9]{6}') { throw 'Missing code' }
    return $Matches[0]
}
$user = Test-Api POST auth/login 200 $null @{account='demo.customer';password=$conf.DemoPassword}
$a = $user.accessToken
$staff = Get-SessionToken demo.staff
Test-Api POST auth/verify-email/request 409 $a
$profile = @{currentPassword=$conf.DemoPassword;fullName='Buyer';phone='0909999999';address='HCM';email=$email}
Test-Api PUT "auth/$($user.userId)/profile" 204 $a $profile
Test-Api POST auth/verify-email/request 202 $a
$verify = Read-Code 'Xác minh'
Test-Api POST auth/verify-email 204 $a @{code=$verify}
Test-Api POST auth/verify-email 400 $a @{code=$verify}
Assert-Equal (Test-Api GET auth/email 200 $a).verified $true
Test-Api POST auth/register 201 $null @{username='another';phone='0900000001';password=$conf.DemoPassword}
$b = Get-SessionToken another
$address = @{receiver='Buyer';phone='0909999999';address='Home';isDefault=$false}
$id = Test-Api POST customer/addresses 200 $a $address
$address.address='Office'
$address.isDefault=$true
$office = Test-Api POST customer/addresses 200 $a $address
Test-Api PUT "customer/addresses/$office" 404 $b $address
Test-Api DELETE "customer/addresses/$office" 404 $b
$rows = @(Test-Api GET customer/addresses 200 $a)
Assert-Equal $rows[0].id $office
Assert-Equal $rows[1].isDefault $false
Test-Api DELETE "customer/addresses/$office" 204 $a
Assert-Equal (Test-Api GET customer/addresses 200 $a).isDefault $true
Test-Api PUT customer/favorites/1 403 $staff
Test-Api PUT customer/favorites/1 204 $a
Test-Api PUT customer/favorites/1 204 $a
Assert-Equal (Test-Api GET books/1 200 $b).isFavorite $false
$book = Test-Api GET books/1 200 $a
Assert-Equal $book.isFavorite $true
Test-Api DELETE customer/favorites/1 204 $a
$review = @{stars=5;comment='Great'}
Test-Api POST customer/books/1/reviews 409 $a $review
Test-Api POST cart/1 204 $a @{quantity=1}
$order = Test-Api POST orders 201 $a @{receiverName='Buyer';shippingAddress='Home';phone=$address.phone;items=@(@{bookId=1;quantity=1;unitPrice=$book.price})}
if (!(Read-Letter "Đã nhận đơn #$order").Contains("#$order")) { throw 'Order email mismatch' }
Test-Api POST "orders/$order/reorder" 404 $b
Test-Api POST "orders/$order/reorder" 204 $a
Assert-Equal (Test-Api GET cart 200 $a).quantity 1
Test-Api POST customer/books/1/reviews 409 $a $review
$from='Pending'
foreach ($to in 'Confirmed','Shipping','Completed') {
    Test-Api POST "staff/orders/$order/status" 204 $staff @{from=$from;to=$to}
    $from=$to
}
Test-Api POST customer/books/1/reviews 204 $a $review
Test-Api POST customer/books/1/reviews 409 $a $review
Assert-Equal (Test-Api GET customer/books/1 200 $a).reviews[0].stars 5
Assert-Equal (Test-Api GET books/1 200 $a).sold 1
& "$PSScriptRoot/commerce.ps1"
$null = Invoke-TestSql ('INSERT INTO "Notifications" ("UserId","Title","Message","IsRead","CreatedAt") SELECT {0},''History'',n::text,false,now() FROM generate_series(1,55) n' -f $user.userId)
$first = Test-Api GET notifications 200 $a
Assert-Equal $first.items.Count 50
Assert-Equal $first.hasMore $true
$cursor = $first.items[-1].id
$older = Test-Api GET "notifications?before=$cursor" 200 $a
Assert-Equal $older.hasMore $false
Assert-Equal $older.items[0].message '5'
Assert-Equal ($older.items[0].id -lt $cursor) $true
Test-Api PUT "notifications/$cursor/read" 404 $b
Test-Api POST auth/forgot-password 202 $null @{email=$email}
$reset = @{email=$email;password=[guid]::NewGuid().ToString('N');code=(Read-Code 'Đặt lại')}
Test-Api POST auth/reset-password 204 $null $reset
Test-Api POST auth/reset-password 400 $null $reset
Test-Api GET cart 401 $a
$next = Test-Api POST auth/login 200 $null @{account='demo.customer';password=$reset.password}
$profile.currentPassword=$reset.password
$profile.email="changed-$email"
Test-Api PUT "auth/$($user.userId)/profile" 204 $next.accessToken $profile
Assert-Equal (Test-Api GET auth/email 200 $next.accessToken).verified $false
Write-Host 'PASS customer and OTP integration'
