$admin = Get-SessionToken demo.admin
$offer = @{ code='BOOK11';percent=10;minimum=1;endsUtc=[datetime]::UtcNow.AddDays(2) }
Test-Api PUT commerce/offers 403 $staff $offer
Test-Api PUT commerce/offers 204 $admin $offer
Assert-Equal (Test-Api GET commerce/offers 200 $a).code BOOK11
Test-Api GET commerce/reviews 403 $a
$r = Test-Api GET commerce/reviews 200 $admin
Test-Api PUT "commerce/reviews/$($r.id)/true" 204 $admin
Assert-Equal (Test-Api GET books/1 200 $a).reviewCount 0
Test-Api PUT "commerce/reviews/$($r.id)/false" 204 $admin
$case = "commerce/orders/$order"
$ask = @{action='Return';note='Wrong edition'}
Test-Api POST $case 404 $b $ask
Test-Api POST $case 204 $a $ask
Test-Api POST $case 409 $a $ask
Test-Api POST $case 204 $staff @{action='Good';note='Received'}
$refund = @{action='Refund';note='receipt-001'}
Test-Api POST $case 403 $staff $refund
Test-Api POST $case 204 $admin $refund
Test-Api POST $case 409 $admin $refund
Assert-Equal (Test-Api GET commerce/orders 200 $a).state Refunded
Test-Api GET orders/quote?coupon=INVALID 409 $a
$q = Test-Api GET 'orders/quote?coupon=BOOK11&express=true' 200 $a
Assert-Equal $q.points 0
Assert-Equal $q.shipping 30000
Assert-Equal $q.discount ([math]::Floor($book.price/10))
$payload=@{receiverName='Buyer';shippingAddress='Home';phone=$address.phone;items=@(@{bookId=1;quantity=1;unitPrice=$book.price});coupon='BOOK11';express=$true;online=$true;expectedTotal=1}
Test-Api POST orders 409 $a $payload
$payload.expectedTotal=$q.total
$online = Test-Api POST orders 201 $a $payload
Test-Api GET orders/quote?coupon=BOOK11 409 $a
Test-Api GET "vnpay/$online" 404 $b
$link = (Test-Api GET "vnpay/$online" 200 $a).url
if ($link -notmatch '^https://sandbox.vnpayment.vn/.*vnp_TxnRef=([a-f0-9]{32})') { throw 'Bad sandbox URL' }
$refNo = $Matches[1]
Test-Api POST "staff/orders/$online/status" 409 $staff @{from='Pending';to='Confirmed'}
function Send-Receipt($amount,$expected,$number=123456) {
    $query = "vnp_Amount=$amount&vnp_ResponseCode=00&vnp_TmnCode=TEST0001&vnp_TransactionNo=$number&vnp_TransactionStatus=00&vnp_TxnRef=$refNo"
    $mac = [Security.Cryptography.HMACSHA512]::HashData([Text.Encoding]::UTF8.GetBytes($testSecret),[Text.Encoding]::UTF8.GetBytes($query))
    $reply = (Send-Api GET "vnpay/ipn?${query}&vnp_SecureHash=$([Convert]::ToHexString($mac))").Result
    Assert-Equal ($reply.Content.ReadAsStringAsync().Result | ConvertFrom-Json).RspCode $expected
}
Assert-Equal (Test-Api GET vnpay/ipn 200).RspCode '97'
Send-Receipt 1 '04'
Send-Receipt ($q.total*100) '00'
Send-Receipt ($q.total*100) '02'
Test-Api POST "orders/$online/cancel" 409 $a
$step='Pending'
foreach ($target in 'Confirmed','Shipping','Completed') {
    Test-Api POST "staff/orders/$online/status" 204 $staff @{from=$step;to=$target}
    $step=$target
}
Test-Api POST "commerce/orders/$online" 204 $a @{action='Exchange';note='Torn'}
Test-Api POST "commerce/orders/$online" 204 $staff @{action='Damaged';note='Replaced'}
Assert-Equal (Test-Api GET orders/quote 200 $a).points ([math]::Floor(($q.total-$q.shipping)/10000))
$before = (Test-Api GET books/1 200 $a).stockQuantity
Test-Api POST cart/1 204 $a @{quantity=1}
$payload.Remove('coupon')
$payload.express=$false
$payload.expectedTotal=$book.price
$expired = Test-Api POST orders 201 $a $payload
$link = (Test-Api GET "vnpay/$expired" 200 $a).url
if ($link -notmatch 'vnp_TxnRef=([a-f0-9]{32})') { throw 'Missing reference' }
$refNo = $Matches[1]
$null = Invoke-TestSql ('UPDATE "Orders" SET "OrderDate"=now()-interval ''20 minutes'' WHERE "Id"={0}' -f $expired)
for ($i=0; $i -lt 20; $i++) {
    if ((Test-Api GET "orders/$expired" 200 $a).status -eq 'Cancelled') { break }
    Start-Sleep 1
}
Assert-Equal (Test-Api GET "orders/$expired" 200 $a).status Cancelled
Assert-Equal (Test-Api GET books/1 200 $a).stockQuantity $before
Send-Receipt ($book.price*100) '00' 987654
$late = (Test-Api GET commerce/orders 200 $a)[0]
Assert-Equal $late.state RefundDue
Assert-Equal $late.evidence $null
$check = (Test-Api GET commerce/orders 200 $admin)[0]
if ($check.evidence -notlike '*987654*') { throw 'Missing reconciliation reference' }
Assert-Equal (Test-Api GET books/1 200 $a).stockQuantity $before
Write-Host 'PASS commerce'
& "$PSScriptRoot/operations.ps1"
