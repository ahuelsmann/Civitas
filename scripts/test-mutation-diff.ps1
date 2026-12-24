param(
    [Parameter(Mandatory)] [string] $SampleCheckout,
    [Parameter(Mandatory)] [string] $Base,
    [ValidateSet('since', 'whole')] [string] $First = 'since',
    [switch] $Span,
    [switch] $DryRun,
    [switch] $WorkingTree
)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path -LiteralPath $SampleCheckout).Path
$toolRoot = Split-Path -Parent $PSScriptRoot

function Read-SampleGit {
    $result = & git -C $repository @args
    if ($LASTEXITCODE -ne 0) { throw "Git could not inspect the sample checkout." }
    $result
}

$spanMode = $Span -or $DryRun -or $WorkingTree
if ($spanMode) {
    $spanScript = Join-Path $toolRoot 'tools/ci/span_mutation.py'
    $spanArgs = @('--repository', $repository, '--base', $Base)
    if ($WorkingTree) { $spanArgs += '--working-tree' }
    $json = & python -B $spanScript @spanArgs
    if ($LASTEXITCODE -ne 0) { throw ($json -join "`n") }
    $plan = $json | ConvertFrom-Json
    if ($DryRun) {
        $json
        return
    }
    $settings = Get-Content -Raw -LiteralPath (Join-Path $toolRoot 'stryker-config.json') | ConvertFrom-Json
    if ($settings.'stryker-config'.'coverage-analysis' -ne 'perTest') {
        throw 'The local span experiment requires perTest coverage.'
    }
    $settings.'stryker-config' | Add-Member -NotePropertyName mutate -NotePropertyValue @($plan.patterns)
    $modes = @('span')
} else {
    $head = Read-SampleGit rev-parse --verify HEAD
    $baseCommit = Read-SampleGit rev-parse --verify "${Base}^{commit}"
    if (Read-SampleGit status --porcelain --untracked-files=normal) {
        throw 'Use a clean detached sample checkout.'
    }
    & git -C $repository symbolic-ref --quiet HEAD
    if ($LASTEXITCODE -ne 1) { throw 'Use a detached sample checkout.' }
    & git -C $repository merge-base --is-ancestor $baseCommit $head
    if ($LASTEXITCODE -ne 0) { throw 'The baseline must be an ancestor of the sample head.' }

    $coreChanges = @(Read-SampleGit diff --name-only --no-renames $baseCommit $head -- src/Civitas.Core)
    if (-not $coreChanges) { throw 'This paired experiment requires a Core source change.' }
    $patterns = foreach ($path in $coreChanges) {
        if ($path -notmatch '^src/Civitas\.Core/[A-Za-z0-9_./-]+\.cs$' -or
            -not (Test-Path -LiteralPath (Join-Path $repository $path) -PathType Leaf)) {
            throw "The whole-file comparison cannot isolate $path."
        }
        '**/' + $path.Substring('src/Civitas.Core/'.Length)
    }
    $second = if ($First -eq 'since') { 'whole' } else { 'since' }
    Write-Host "Run order: $First, $second. Compare both orders when measuring a shared checkout."
    $modes = @($First, $second)
}

$artifactName = "mutation-diff-$([guid]::NewGuid().ToString('N'))"
$artifacts = Join-Path $repository "artifacts/$artifactName"
New-Item -ItemType Directory -Path $artifacts | Out-Null
Write-Host "Diagnostic artifacts: $artifacts"
if ($spanMode) {
    $settings | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $artifacts 'stryker-config.json')
} else {
    Copy-Item -LiteralPath (Join-Path $toolRoot 'stryker-config.json') -Destination $artifacts
}
$config = "../../artifacts/$artifactName/stryker-config.json"
$results = @{}

Push-Location (Join-Path $repository 'tests/Civitas.Core.Tests')
try {
    & dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'The pinned Stryker tool could not be restored.' }

    foreach ($mode in $modes) {
        $scope = @(if ($mode -eq 'since') {
            "--since:${baseCommit}"
        } elseif ($mode -eq 'whole') {
            foreach ($pattern in $patterns) {
                '--mutate'
                $pattern
            }
        })
        $output = Join-Path $artifacts $mode
        $log = Join-Path $artifacts "$mode.log"
        $timer = [Diagnostics.Stopwatch]::StartNew()
        & dotnet stryker --config-file $config --break-at 0 --skip-version-check --output $output @scope *> $log
        $exitCode = $LASTEXITCODE
        $timer.Stop()
        Write-Host "$mode : $($timer.Elapsed), exit $exitCode"
        if ($exitCode -ne 0) { throw "Stryker failed. See $log." }
        $reports = @(Get-ChildItem -LiteralPath $output -Filter mutation-report.json -Recurse -File)
        if ($reports.Count -ne 1) { throw "Expected one Stryker report under $output." }
        $results[$mode] = $reports[0].FullName
    }
}
finally {
    Pop-Location
}

if ($spanMode) {
    $verifiedJson = & python -B $spanScript @spanArgs --report $results['span']
    if ($LASTEXITCODE -ne 0) { throw ($verifiedJson -join "`n") }
    $verified = $verifiedJson | ConvertFrom-Json
    if ($verified.fingerprint -ne $plan.fingerprint -or $verified.head -ne $plan.head -or $verified.base -ne $plan.base) {
        throw 'The sampled sources or Git reference changed while Stryker was running.'
    }
    $verifiedJson
    return
}

& python -B (Join-Path $toolRoot 'tools/ci/diff_mutation.py') --repository $repository --base $baseCommit --head $head --since $results['since'] --whole $results['whole']
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
