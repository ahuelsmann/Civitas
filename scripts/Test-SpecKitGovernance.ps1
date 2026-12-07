[CmdletBinding()]
param(
    [string] $RepositoryRoot = (Split-Path -Parent $PSScriptRoot)
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-StructuredIssueNumber([string] $Text) {
    $pattern = '(?im)^\*\*(?:GitHub Issue|Tracking Issue)(?:\*\*:|:\*\*)\s*(?:#(?<num>\d+)|https://github\.com/[^/\s]+/[^/\s]+/issues/(?<num>\d+))\s*$'
    $match = [regex]::Match($Text, $pattern)
    if (-not $match.Success) {
        return $null
    }

    return $match.Groups['num'].Value
}

$RepositoryRoot = (Resolve-Path -LiteralPath $RepositoryRoot).Path
$specsRoot = Join-Path $RepositoryRoot 'specs'

if (-not (Test-Path -LiteralPath $specsRoot -PathType Container)) {
    throw "Required directory 'specs/' does not exist at '$specsRoot'."
}

$specsReadme = Join-Path $specsRoot 'README.md'
if (-not (Test-Path -LiteralPath $specsReadme -PathType Leaf) -or
    [string]::IsNullOrWhiteSpace((Get-Content -LiteralPath $specsReadme -Raw))) {
    throw "Required file 'specs/README.md' is missing or empty."
}

$errors = [Collections.Generic.List[string]]::new()
$featureDirs = @(Get-ChildItem -LiteralPath $specsRoot -Directory | Sort-Object Name)

foreach ($dir in $featureDirs) {
    $relativeDir = "specs/$($dir.Name)"
    if ($dir.Name -cnotmatch '^\d{3}-[a-z0-9]+(?:-[a-z0-9]+)*$') {
        $errors.Add("$relativeDir must follow lowercase 'specs/<NNN>-<slug>/' naming (e.g., specs/001-multiscale-maps/).")
        continue
    }

    $issueNumbers = @{}
    foreach ($requiredFile in @('spec.md', 'plan.md', 'tasks.md')) {
        $filePath = Join-Path $dir.FullName $requiredFile
        $relativeFile = "$relativeDir/$requiredFile"

        if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
            $errors.Add("$relativeFile is required for every feature specification directory.")
            continue
        }

        $content = Get-Content -LiteralPath $filePath -Raw
        if ([string]::IsNullOrWhiteSpace($content)) {
            $errors.Add("$relativeFile must not be empty.")
            continue
        }

        if ($requiredFile -in @('spec.md', 'plan.md')) {
            $issueNumber = Get-StructuredIssueNumber $content
            if ($null -eq $issueNumber) {
                $errors.Add("$relativeFile must declare a structured '**GitHub Issue:** #<N>' (or issue URL) metadata line.")
            }
            else {
                $issueNumbers[$requiredFile] = $issueNumber
            }
        }

        if ($requiredFile -eq 'tasks.md') {
            if ($content -notmatch '(?m)^- \[[ xX]\] T\d{3}\b') {
                $errors.Add("$relativeFile must contain at least one Spec-Kit task checklist item ('- [ ] T001 ...').")
            }

            if ($content -notmatch '(?im)^- \[[ xX]\] T\d{3}.*\b(?:dotnet\s+test|unit\s+tests?|architecture\s+tests?|headless(?:-check)?|Test-SpecKitGovernance|Test-TestRunResults)\b') {
                $errors.Add("$relativeFile must include an explicit automated verification task (unit tests, architecture tests, headless check, or dotnet test).")
            }
        }
    }

    if ($issueNumbers.ContainsKey('spec.md') -and $issueNumbers.ContainsKey('plan.md') -and
        $issueNumbers['spec.md'] -ne $issueNumbers['plan.md']) {
        $errors.Add("$relativeDir/spec.md (#$($issueNumbers['spec.md'])) and plan.md (#$($issueNumbers['plan.md'])) reference different GitHub issues.")
    }
}

if ($errors.Count -gt 0) {
    throw "Spec-Kit governance validation failed:`n - $($errors -join "`n - ")"
}

Write-Host "Spec-Kit governance passed: $($featureDirs.Count) feature spec directory(ies) checked (specs/README.md present)."
