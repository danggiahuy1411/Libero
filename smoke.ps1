#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$demo = (ConvertFrom-StringData (Get-Content "$PSScriptRoot/.env" -Raw)).DemoPassword
function Test-Endpoint($method, $path, $status, $token, $payload) {
    $params = @{}
    if ($token) { $params.Headers = @{ Authorization = "Bearer $token" } }
    if ($payload) { $params.Body = ConvertTo-Json $payload }
    $result = Invoke-WebRequest "http://localhost:5000/api/$path" -Method $method -ContentType application/json -SkipHttpErrorCheck @params
    if ($result.StatusCode -ne $status) { throw "$method $path expected $status got $($result.StatusCode)" }
    Write-Host "PASS $method $path $status"
    if ($result.Content -and $status -eq 200) { $result.Content | ConvertFrom-Json }
}
Test-Endpoint GET books 401
Test-Endpoint GET users 401
Test-Endpoint POST auth/login 401 $null @{account='demo.customer';password='invalid'}
foreach ($role in 'customer','staff','admin') {
    $user = Test-Endpoint POST auth/login 200 $null @{account="demo.$role";password=$demo}
    if ($user.roleName -ne $role) { throw 'Role mismatch' }
    $token = $user.accessToken
    if (!(Test-Endpoint GET books 200 $token)) { throw 'Empty catalog' }
    $inventory = if ($role -eq 'customer') {403} else {200}
    $users = if ($role -eq 'admin') {200} else {403}
    $null = Test-Endpoint GET books/inventory $inventory $token
    $null = Test-Endpoint GET users $users $token
    $change = @{currentPassword='wrong';newPassword='NewPass123!'}
    Test-Endpoint PUT "auth/$($user.userId)/password" 401 $token $change
    Test-Endpoint PUT 'auth/999999/password' 403 $token $change
    Test-Endpoint POST auth/logout 204 $token
    Test-Endpoint GET books 401 $token
}
