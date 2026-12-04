param([switch]$SkipBrowser)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($env:IT_SUPPORT_TEST_SQL_BASE)) {
    throw 'Set IT_SUPPORT_TEST_SQL_BASE explicitly to a SQL Server connection without an application catalog.'
}
$connection = [System.Data.SqlClient.SqlConnectionStringBuilder]::new($env:IT_SUPPORT_TEST_SQL_BASE)
$initialCatalog = [string]$connection['Initial Catalog']
if (($initialCatalog -and $initialCatalog -ne 'master') -or
    -not $connection['Data Source'] -or $connection['AttachDbFilename'] -or $connection['Failover Partner']) {
    throw 'IT_SUPPORT_TEST_SQL_BASE must name a server and may only specify the master catalog.'
}
$catalog = 'ITSupport_Test_' + [Guid]::NewGuid().ToString('N')
$connection['Initial Catalog'] = $catalog
if ($connection['Initial Catalog'] -cne $catalog) { throw 'Could not select the isolated catalog.' }

$bytes = New-Object byte[] 48
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
$env:IT_SUPPORT_TEST_RUN = '1'
$env:IT_SUPPORT_TEST_SQL = $connection.get_ConnectionString()
$env:IT_SUPPORT_TEST_JWT = [Convert]::ToBase64String($bytes)

Push-Location -LiteralPath $root
try {
    dotnet test ITSupportSystem.sln -c Release --collect 'XPlat Code Coverage' --results-directory backend/tests/TestResults --logger trx
    if ($LASTEXITCODE -ne 0) { throw 'Backend test suite failed.' }
    if (-not $SkipBrowser) {
        npm.cmd --prefix frontend run test:e2e
        if ($LASTEXITCODE -ne 0) { throw 'Browser test suite failed.' }
    }
} finally {
    Pop-Location
    Remove-Item Env:IT_SUPPORT_TEST_RUN,Env:IT_SUPPORT_TEST_SQL,Env:IT_SUPPORT_TEST_JWT -ErrorAction SilentlyContinue
}
