#requires -Version 7.0
param([ValidatePattern('^shoptest_[a-f0-9]{32}$')][string]$TestDatabase)
$baseUrl = if ($TestDatabase) { 'http://127.0.0.1:5189' } else { 'http://localhost:5000' }
$ErrorActionPreference = 'Stop'
$demo = (ConvertFrom-StringData (Get-Content "$PSScriptRoot/.env" -Raw)).DemoPassword
function Test-Endpoint($method, $path, $status, $token, $payload) {
    $params = @{}
    if ($token) { $params.Headers = @{ Authorization = "Bearer $token" } }
    if ($payload) { $params.Body = ConvertTo-Json $payload }
    $result = Invoke-WebRequest "$baseUrl/api/$path" -Method $method -ContentType application/json -SkipHttpErrorCheck @params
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
    Test-Endpoint PUT "auth/$($user.userId)/password" 422 $token $change
    Test-Endpoint PUT 'auth/999999/password' 403 $token $change
    Test-Endpoint POST auth/logout 204 $token
    Test-Endpoint GET books 401 $token
}

# Only the disposable account created below is removed from the local Compose database.
$name = "test_$([guid]::NewGuid().ToString('N'))"
$phone = "09$(Get-Random -Minimum 10000000 -Maximum 99999999)"
$password = [guid]::NewGuid().ToString('N')
$registration = @{username=$name;phone=$phone;password=$password;roleId=3}
Test-Endpoint POST auth/register 400 $null @{username=$name;phone='abc';password=$password}
Test-Endpoint POST auth/register 201 $null $registration
try {
    Test-Endpoint POST auth/register 409 $null $registration
    $login = @{account=$name;password=$password}
    $account = Test-Endpoint POST auth/login 200 $null $login
    if ($account.roleName -ne 'Customer') { throw 'Unexpected registration role' }
    $path = "auth/$($account.userId)"
    $profile = @{currentPassword=$password;fullName='Test';email='test@example.org';phone=$phone;address='Test';identityCard='000000000001'}
    Test-Endpoint PUT 'auth/999999/profile' 403 $account.accessToken $profile
    Test-Endpoint PUT "$path/profile" 204 $account.accessToken $profile
    $profile.identityCard = ''
    Test-Endpoint PUT "$path/profile" 204 $account.accessToken $profile
    $profile.phone = 'abc'
    Test-Endpoint PUT "$path/profile" 400 $account.accessToken $profile
    $new = [guid]::NewGuid().ToString('N')
    Test-Endpoint PUT "$path/password" 204 $account.accessToken @{currentPassword=$password;newPassword=$new}
    Test-Endpoint GET books 401 $account.accessToken
    Test-Endpoint POST auth/login 401 $null $login
    $updated = Test-Endpoint POST auth/login 200 $null @{account=$phone;password=$new}
    if ($updated.fullName -ne 'Test') { throw 'Profile mismatch' }
    Test-Endpoint POST auth/logout 204 $updated.accessToken
} finally {
    if (!$TestDatabase) {
        $sql = 'DELETE FROM "Users" WHERE "Username" = ''{0}'' AND "RoleId" = 1;' -f $name
        $sql | docker compose --project-directory $PSScriptRoot exec -T db psql -v ON_ERROR_STOP=1 -U libero
        if ($LASTEXITCODE) { throw 'Test account cleanup failed' }
    }
}
