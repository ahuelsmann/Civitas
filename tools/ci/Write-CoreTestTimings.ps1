# Reuse the normal Release TRX reports. These times exclude mutation instrumentation.
param([Parameter(Mandatory)][string]$Path)

$ErrorActionPreference = 'Stop'
$invariant = [Globalization.CultureInfo]::InvariantCulture
$timings = foreach ($file in Get-ChildItem -LiteralPath $Path -Recurse -File -Filter '*.trx') {
    [xml]$trx = Get-Content -LiteralPath $file.FullName -Raw -Encoding utf8
    $core = @{}
    foreach ($test in $trx.TestRun.TestDefinitions.UnitTest) {
        if ($test.storage -match '(^|[\\/])Civitas\.Core\.Tests\.dll$') {
            $core[$test.id] = $test.TestMethod.className
        }
    }

    foreach ($result in $trx.TestRun.Results.UnitTestResult) {
        if ($core.ContainsKey($result.testId) -and $result.duration) {
            [pscustomobject]@{
                Duration = [TimeSpan]::Parse($result.duration, $invariant)
                Class = $core[$result.testId]
                Test = $result.testName
                Outcome = $result.outcome
            }
        }
    }
}

if (-not $timings) { throw 'No timed Civitas.Core.Tests results found in Release TRX reports.' }
$slowest = $timings | Sort-Object Duration -Descending | Select-Object -First 20
$slowest | Export-Csv -LiteralPath (Join-Path $Path 'core-slowest-20.csv')
$slowest | Format-Table -Wrap
