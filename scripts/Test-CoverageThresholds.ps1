[CmdletBinding()]
param(
    # Cobertura XML file(s) or directories containing coverage.cobertura.xml from `dotnet test --collect:"XPlat Code Coverage"`.
    [Parameter(Mandatory)]
    [string[]] $Path,

    [ValidateRange(0.0, 100.0)]
    [double] $MinimumLinePercent = 98.0,

    [ValidateRange(0.0, 100.0)]
    [double] $MinimumBranchPercent = 94.0,

    [string] $RequiredPackage = 'Civitas.Core'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function ConvertTo-Percent([object] $Rate) {
    $rawRate = [string] $Rate
    [double] $parsedRate = 0.0
    if (-not [double]::TryParse(
            $rawRate,
            [Globalization.NumberStyles]::Float,
            [Globalization.CultureInfo]::InvariantCulture,
            [ref] $parsedRate) -or
        [double]::IsNaN($parsedRate) -or
        [double]::IsInfinity($parsedRate) -or
        $parsedRate -lt 0.0 -or
        $parsedRate -gt 1.0) {
        throw "Invalid coverage rate '$rawRate' (expected finite value in [0, 1])."
    }

    return $parsedRate * 100.0
}

$coverageFiles = [Collections.Generic.List[string]]::new()
$seenPaths = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$seenHashes = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)

foreach ($entry in $Path) {
    $candidates = @()
    if (Test-Path -LiteralPath $entry -PathType Container) {
        $candidates = @(Get-ChildItem -LiteralPath $entry -Recurse -File -Filter 'coverage.cobertura.xml' | Sort-Object FullName | ForEach-Object FullName)
    }
    elseif (Test-Path -LiteralPath $entry -PathType Leaf) {
        $candidates = @((Resolve-Path -LiteralPath $entry).Path)
    }
    else {
        throw "Coverage path '$entry' does not exist."
    }

    foreach ($candidate in $candidates) {
        if (-not $seenPaths.Add($candidate)) {
            continue
        }

        # VSTest writes identical Cobertura attachments under both <guid>/ and <trx>/In/<host>/; deduplicate by content hash.
        $fileHash = (Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash
        if ($seenHashes.Add($fileHash)) {
            $coverageFiles.Add($candidate)
        }
    }
}

if ($coverageFiles.Count -eq 0) {
    throw "No coverage.cobertura.xml files found under '$($Path -join ', ')'."
}

$matchedPackages = [Collections.Generic.List[pscustomobject]]::new()

foreach ($file in $coverageFiles) {
    [xml] $coverage = Get-Content -Raw -LiteralPath $file
    $linesValidAttr = $coverage.coverage.'lines-valid'
    $linesValid = if ([string]::IsNullOrWhiteSpace([string] $linesValidAttr)) { 0L } else { [int64] $linesValidAttr }
    if ($linesValid -le 0) {
        throw "Cobertura report '$file' contains no instrumented lines (lines-valid=$linesValid). Ensure portable PDBs are enabled (-p:DebugType=portable -p:DebugSymbols=true)."
    }

    $packages = @($coverage.coverage.packages.package)
    foreach ($package in $packages) {
        if ($null -eq $package) { continue }
        if ([string] $package.name -eq $RequiredPackage) {
            $matchedPackages.Add([pscustomobject]@{
                File = $file
                Package = $package
            })
        }
    }
}

if ($matchedPackages.Count -eq 0) {
    throw "Coverage report(s) under '$($Path -join ', ')' do not contain package '$RequiredPackage'."
}

if ($matchedPackages.Count -gt 1) {
    throw "Found $($matchedPackages.Count) Cobertura reports containing '$RequiredPackage'; clean the results directory before running coverage checks."
}

$targetPackage = $matchedPackages[0].Package
$linePercent = ConvertTo-Percent $targetPackage.'line-rate'
$branchPercent = ConvertTo-Percent $targetPackage.'branch-rate'

$failures = [Collections.Generic.List[string]]::new()
if ($linePercent -lt $MinimumLinePercent) {
    $failures.Add(
        "$RequiredPackage line coverage $($linePercent.ToString('F2', [Globalization.CultureInfo]::InvariantCulture))% is below minimum $($MinimumLinePercent.ToString('F2', [Globalization.CultureInfo]::InvariantCulture))%.")
}

if ($branchPercent -lt $MinimumBranchPercent) {
    $failures.Add(
        "$RequiredPackage branch coverage $($branchPercent.ToString('F2', [Globalization.CultureInfo]::InvariantCulture))% is below minimum $($MinimumBranchPercent.ToString('F2', [Globalization.CultureInfo]::InvariantCulture))%.")
}

Write-Host "$RequiredPackage line coverage: $($linePercent.ToString('F2', [Globalization.CultureInfo]::InvariantCulture))% (minimum $($MinimumLinePercent.ToString('F2', [Globalization.CultureInfo]::InvariantCulture))%)"
Write-Host "$RequiredPackage branch coverage: $($branchPercent.ToString('F2', [Globalization.CultureInfo]::InvariantCulture))% (minimum $($MinimumBranchPercent.ToString('F2', [Globalization.CultureInfo]::InvariantCulture))%)"

if ($failures.Count -gt 0) {
    throw "Coverage threshold failures:`n - $($failures -join "`n - ")"
}
