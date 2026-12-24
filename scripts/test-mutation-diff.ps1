<#
.SYNOPSIS
Runs Stryker.NET mutation testing only on C# files changed against a base Git ref.

.DESCRIPTION
Compares the current branch (and optionally uncommitted working-tree changes) against -BaseRef
(default: origin/main) for .cs files under src/Civitas.Core/ and src/Civitas.Application/.
If zero C# source files changed in those projects, Stryker is skipped cleanly with exit code 0.
Otherwise, dotnet-stryker runs only against the changed files using the threshold in stryker-config.json.

.PARAMETER BaseRef
Git base ref or commit SHA to compare against (default: origin/main).

.PARAMETER RepositoryRoot
Path to the repository or worktree root (default: parent of the scripts directory).

.PARAMETER CoverageAnalysis
Stryker coverage-analysis mode for diff runs: off (default, fastest for small diffs), all, or perTest.

.PARAMETER BreakAt
Minimum mutation score percentage before failing. Defaults to thresholds.break in stryker-config.json.

.PARAMETER CommittedOnly
Inspect only committed changes between BaseRef and HEAD, ignoring working-tree edits.

.PARAMETER DryRun
Classify changed files and print planned Stryker targets without executing dotnet stryker.

.EXAMPLE
./scripts/test-mutation-diff.ps1

.EXAMPLE
./scripts/test-mutation-diff.ps1 -BaseRef HEAD~1 -DryRun
#>
[CmdletBinding()]
param(
    [string] $BaseRef = 'origin/main',
    [string] $RepositoryRoot = (Split-Path -Parent $PSScriptRoot),
    [ValidateSet('off', 'all', 'perTest')]
    [string] $CoverageAnalysis = 'off',
    [ValidateRange(-1, 100)]
    [int] $BreakAt = -1,
    [switch] $CommittedOnly,
    [switch] $DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$RepositoryRoot = [IO.Path]::GetFullPath((Resolve-Path -LiteralPath $RepositoryRoot).Path)
$configPath = Join-Path $RepositoryRoot 'stryker-config.json'
if (-not (Test-Path -LiteralPath $configPath -PathType Leaf)) {
    throw "Required Stryker config not found at '$configPath'."
}

function Invoke-GitBytes([string[]] $Arguments) {
    $start = [Diagnostics.ProcessStartInfo]::new('git')
    $start.WorkingDirectory = $RepositoryRoot
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    foreach ($argument in $Arguments) { $start.ArgumentList.Add($argument) }

    $process = [Diagnostics.Process]::Start($start)
    try {
        $mem = [IO.MemoryStream]::new()
        $process.StandardOutput.BaseStream.CopyTo($mem)
        $stderr = $process.StandardError.ReadToEnd()
        $process.WaitForExit()
        return [pscustomobject]@{
            ExitCode = $process.ExitCode
            Bytes    = $mem.ToArray()
            Stderr   = $stderr
        }
    }
    finally {
        $process.Dispose()
    }
}

function Split-NullStrings([byte[]] $Bytes) {
    if ($null -eq $Bytes -or $Bytes.Length -eq 0) {
        return @()
    }

    $text = [Text.Encoding]::UTF8.GetString($Bytes)
    return @($text.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries))
}

$verifyBase = Invoke-GitBytes @('rev-parse', '--verify', '--quiet', "$BaseRef^{commit}")
if ($verifyBase.ExitCode -ne 0) {
    throw "Base ref '$BaseRef' could not be resolved to a commit in '$RepositoryRoot'. Fetch origin or pass -BaseRef."
}

$mergeBase = Invoke-GitBytes @('merge-base', $BaseRef, 'HEAD')
$diffRange = if ($mergeBase.ExitCode -eq 0) { "$BaseRef...HEAD" } else { "$BaseRef..HEAD" }

$committedDiff = Invoke-GitBytes @('diff', '--name-only', '-z', '--diff-filter=ACMR', $diffRange, '--')
if ($committedDiff.ExitCode -ne 0) {
    throw "git diff failed for range '$diffRange': $($committedDiff.Stderr)"
}

$candidatePaths = [Collections.Generic.List[string]]::new()
foreach ($item in (Split-NullStrings $committedDiff.Bytes)) {
    $candidatePaths.Add($item)
}

if (-not $CommittedOnly) {
    $workTreeDiff = Invoke-GitBytes @('diff', '--name-only', '-z', '--diff-filter=ACMR', 'HEAD', '--')
    if ($workTreeDiff.ExitCode -ne 0) {
        throw "git diff HEAD failed: $($workTreeDiff.Stderr)"
    }
    foreach ($item in (Split-NullStrings $workTreeDiff.Bytes)) {
        $candidatePaths.Add($item)
    }

    $untracked = Invoke-GitBytes @('ls-files', '--others', '--exclude-standard', '-z', '--', '*.cs')
    if ($untracked.ExitCode -ne 0) {
        throw "git ls-files failed: $($untracked.Stderr)"
    }
    foreach ($item in (Split-NullStrings $untracked.Bytes)) {
        $candidatePaths.Add($item)
    }
}

$coreFiles = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
$appFiles = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)

foreach ($rawPath in $candidatePaths) {
    $normalized = $rawPath.Replace('\', '/')
    while ($normalized.StartsWith('./', [StringComparison]::Ordinal)) {
        $normalized = $normalized.Substring(2)
    }
    $segments = $normalized.Split('/')
    if ($segments -contains 'obj' -or $segments -contains 'bin' -or $segments -contains '..') {
        continue
    }
    if ($normalized -notmatch '(?i)\.cs$') {
        continue
    }

    $diskPath = Join-Path $RepositoryRoot ($normalized.Replace('/', [IO.Path]::DirectorySeparatorChar))
    if (-not (Test-Path -LiteralPath $diskPath -PathType Leaf)) {
        continue
    }

    if ($normalized.StartsWith('src/Civitas.Core/', [StringComparison]::Ordinal)) {
        [void] $coreFiles.Add($normalized.Substring('src/Civitas.Core/'.Length))
    }
    elseif ($normalized.StartsWith('src/Civitas.Application/', [StringComparison]::Ordinal)) {
        [void] $appFiles.Add($normalized.Substring('src/Civitas.Application/'.Length))
    }
}

Write-Host "Diff-Stryker range: $diffRange (working-tree included: $(-not $CommittedOnly))"
Write-Host "Changed Civitas.Core .cs files: $($coreFiles.Count)"
foreach ($f in $coreFiles) { Write-Host "  - src/Civitas.Core/$f" }
Write-Host "Changed Civitas.Application .cs files: $($appFiles.Count)"
foreach ($f in $appFiles) { Write-Host "  - src/Civitas.Application/$f" }

if ($coreFiles.Count -eq 0 -and $appFiles.Count -eq 0) {
    Write-Host "No changed .cs files in src/Civitas.Core/ or src/Civitas.Application/ relative to '$BaseRef'. Skipping Stryker."
    exit 0
}

$baseConfig = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
$effectiveBreak = if ($BreakAt -ge 0) { $BreakAt } else { [int] $baseConfig.'stryker-config'.thresholds.break }

$targets = @(
    @{
        Key         = 'core'
        Project     = 'Civitas.Core.csproj'
        TestDir     = 'tests/Civitas.Core.Tests'
        TestProject = 'tests/Civitas.Core.Tests/Civitas.Core.Tests.csproj'
        Files       = @($coreFiles)
    },
    @{
        Key         = 'application'
        Project     = 'Civitas.Application.csproj'
        TestDir     = 'tests/Civitas.Application.Tests'
        TestProject = 'tests/Civitas.Application.Tests/Civitas.Application.Tests.csproj'
        Files       = @($appFiles)
    }
)

if ($DryRun) {
    foreach ($target in $targets) {
        if ($target.Files.Count -eq 0) { continue }
        $patterns = @($target.Files | ForEach-Object { "**/$_" }) -join ', '
        Write-Host "[DryRun] Would run Stryker for $($target.Project) (break-at=$effectiveBreak, coverage-analysis=$CoverageAnalysis): $patterns"
    }
    exit 0
}

$artifactsDir = Join-Path $RepositoryRoot 'artifacts'
New-Item -ItemType Directory -Force -Path $artifactsDir | Out-Null

Push-Location -LiteralPath $RepositoryRoot
try {
    & dotnet tool restore
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet tool restore failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}

foreach ($target in $targets) {
    if ($target.Files.Count -eq 0) { continue }

    $targetConfig = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
    $settings = $targetConfig.'stryker-config'
    $settings.project = $target.Project
    $settings.'coverage-analysis' = $CoverageAnalysis
    $settings.thresholds.break = $effectiveBreak
    $mutatePatterns = @($target.Files | ForEach-Object { "**/$_" })
    $settings | Add-Member -NotePropertyName 'mutate' -NotePropertyValue $mutatePatterns -Force

    $generatedConfig = Join-Path $artifactsDir "diff-stryker-$($target.Key).json"
    $targetConfig | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $generatedConfig -Encoding UTF8

    $outputDir = Join-Path $artifactsDir "stryker-diff/$($target.Key)"
    New-Item -ItemType Directory -Force -Path $outputDir | Out-Null

    Push-Location -LiteralPath $RepositoryRoot
    try {
        & dotnet restore $target.TestProject
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet restore $($target.TestProject) failed with exit code $LASTEXITCODE."
        }
    }
    finally {
        Pop-Location
    }

    $testDirFull = Join-Path $RepositoryRoot ($target.TestDir.Replace('/', [IO.Path]::DirectorySeparatorChar))
    $relConfig = [IO.Path]::GetRelativePath($testDirFull, $generatedConfig).Replace('\', '/')
    $relOutput = [IO.Path]::GetRelativePath($testDirFull, $outputDir).Replace('\', '/')

    Write-Host "Running Stryker for $($target.Project) on $($target.Files.Count) file(s) (break-at=$effectiveBreak)..."
    Push-Location -LiteralPath $testDirFull
    try {
        & dotnet stryker --config-file $relConfig --skip-version-check --break-at $effectiveBreak --output $relOutput
        if ($LASTEXITCODE -ne 0) {
            throw "Diff-Stryker failed for $($target.Project) with exit code $LASTEXITCODE."
        }
    }
    finally {
        Pop-Location
    }
}

Write-Host 'Diff-Stryker passed.'
exit 0
