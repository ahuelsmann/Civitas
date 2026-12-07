[CmdletBinding()]
param(
    # TRX result files or directories containing TRX files written by `dotnet test --logger trx`.
    [Parameter(Mandatory)]
    [string[]] $Path,

    # The least number of tests that must have run and passed across all files.
    [ValidateRange(1, [int]::MaxValue)]
    [int] $MinimumPassed = 1,

    # Minimum number of non-empty TRX result files required.
    [ValidateRange(1, [int]::MaxValue)]
    [int] $MinimumFiles = 1,

    # Optional test assembly filenames (e.g., Civitas.Core.Tests.dll) that must appear in the TRX results.
    [string[]] $RequiredAssemblies = @()
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-CounterValue {
    param(
        [Parameter(Mandatory)]
        [System.Xml.XmlElement] $Counters,

        [Parameter(Mandatory)]
        [string] $Name
    )

    $attr = $Counters.Attributes[$Name]
    if ($null -eq $attr -or [string]::IsNullOrWhiteSpace($attr.Value)) {
        return 0
    }

    return [int] $attr.Value
}

$trxFiles = [Collections.Generic.List[string]]::new()
$seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)

foreach ($entry in $Path) {
    if (Test-Path -LiteralPath $entry -PathType Container) {
        $discovered = Get-ChildItem -LiteralPath $entry -Recurse -File -Filter '*.trx' | Sort-Object FullName
        foreach ($item in $discovered) {
            if ($seen.Add($item.FullName)) {
                $trxFiles.Add($item.FullName)
            }
        }
    }
    elseif (Test-Path -LiteralPath $entry -PathType Leaf) {
        $fullPath = (Resolve-Path -LiteralPath $entry).Path
        if ($seen.Add($fullPath)) {
            $trxFiles.Add($fullPath)
        }
    }
    else {
        throw "Test result path '$entry' does not exist; the test run did not produce results."
    }
}

if ($trxFiles.Count -eq 0) {
    throw "No .trx test result files found under '$($Path -join ', ')'."
}

if ($trxFiles.Count -lt $MinimumFiles) {
    throw "Found $($trxFiles.Count) TRX file(s); expected at least $MinimumFiles so no test assembly is silently omitted."
}

$total = 0
$passed = 0
$observedAssemblies = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)

foreach ($file in $trxFiles) {
    [xml] $trx = Get-Content -LiteralPath $file -Raw
    $counters = $trx.TestRun.ResultSummary.Counters
    if ($null -eq $counters) {
        throw "Test result file '$file' has no result counters."
    }

    $fileTotal = Get-CounterValue -Counters $counters -Name 'total'
    $fileExecuted = Get-CounterValue -Counters $counters -Name 'executed'
    $filePassed = Get-CounterValue -Counters $counters -Name 'passed'
    $fileFailed = Get-CounterValue -Counters $counters -Name 'failed'
    $fileError = Get-CounterValue -Counters $counters -Name 'error'
    $fileTimeout = Get-CounterValue -Counters $counters -Name 'timeout'
    $fileAborted = Get-CounterValue -Counters $counters -Name 'aborted'
    $fileNotExecuted = Get-CounterValue -Counters $counters -Name 'notExecuted'
    $fileNotRunnable = Get-CounterValue -Counters $counters -Name 'notRunnable'
    $fileInconclusive = Get-CounterValue -Counters $counters -Name 'inconclusive'
    $fileWarning = Get-CounterValue -Counters $counters -Name 'warning'

    if ($fileTotal -eq 0) {
        throw "Zero tests were executed in '$file' (total == 0)."
    }

    if ($fileFailed -gt 0 -or $fileError -gt 0 -or $fileTimeout -gt 0 -or $fileAborted -gt 0) {
        throw "Test failures in '$file' (failed: $fileFailed, error: $fileError, timeout: $fileTimeout, aborted: $fileAborted)."
    }

    # NUnit Assert.Warn maps to outcome="NotExecuted" with executed < total in TRX counters.
    $fileUnexecuted = [Math]::Max($fileNotExecuted, $fileTotal - $fileExecuted)
    if ($fileNotExecuted -gt 0 -or $fileUnexecuted -gt 0 -or $fileNotRunnable -gt 0 -or $fileInconclusive -gt 0) {
        throw "$fileUnexecuted of $fileTotal tests in '$file' did not execute cleanly (notExecuted: $fileNotExecuted, notRunnable: $fileNotRunnable, inconclusive: $fileInconclusive); every selected test must run."
    }

    if ($fileWarning -gt 0) {
        throw "$fileWarning test(s) in '$file' reported warnings (Assert.Warn); warnings are not allowed in mandatory CI lanes."
    }

    # Guard individual UnitTestResult outcomes even if adapter counters omit non-passing states.
    $unitResults = @($trx.TestRun.Results.UnitTestResult)
    foreach ($result in $unitResults) {
        if ($null -eq $result) { continue }
        $outcome = [string] $result.outcome
        if ($outcome -ne 'Passed') {
            $testName = [string] $result.testName
            throw "Test '$testName' in '$file' had outcome '$outcome' (expected 'Passed')."
        }
    }

    foreach ($unitTest in @($trx.TestRun.TestDefinitions.UnitTest)) {
        if ($null -eq $unitTest) { continue }
        $storage = [string] $unitTest.storage
        if (-not [string]::IsNullOrWhiteSpace($storage)) {
            [void] $observedAssemblies.Add([IO.Path]::GetFileName($storage))
        }
    }

    if ($filePassed -ne $fileTotal) {
        throw "$($fileTotal - $filePassed) of $fileTotal tests in '$file' did not pass."
    }

    $total += $fileTotal
    $passed += $filePassed
}

foreach ($required in $RequiredAssemblies) {
    if (-not $observedAssemblies.Contains($required)) {
        throw "Required test assembly '$required' was missing from the TRX results."
    }
}

if ($passed -lt $MinimumPassed) {
    throw "Only $passed tests passed; expected at least $MinimumPassed. Check the test filter and prerequisites."
}

Write-Host "Test results passed: $passed of $total tests ran and passed across $($trxFiles.Count) TRX file(s)."
