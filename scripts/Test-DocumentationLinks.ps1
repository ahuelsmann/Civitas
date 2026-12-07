[CmdletBinding()]
param(
    # Repository root to scan. Defaults to the repository that contains this script.
    [string] $Root = (Split-Path -Parent $PSScriptRoot),

    # Also request every http(s) link. External servers fail independently of a change, so CI checks
    # internal links only unless -IncludeExternal is passed explicitly.
    [switch] $IncludeExternal,

    # Lists the unique external links instead of checking anything.
    [switch] $ListExternalLinks,

    [ValidateRange(1, 120)]
    [int] $TimeoutSeconds = 20
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Generated outputs and third-party tool directories are excluded.
$excludedPrefixes = @('.specify/', '.agents/', 'skills/', 'artifacts/')
$htmlAttributePattern = '(?i)(?<![-\w])(?:href|src)\s*=\s*(?:"(?<target>[^"]+)"|''(?<target>[^'']+)'')'

function Get-DocumentationFiles {
    $start = [Diagnostics.ProcessStartInfo]::new('git')
    $start.WorkingDirectory = $Root
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.StandardOutputEncoding = [Text.Encoding]::UTF8
    foreach ($arg in @('ls-files', '--cached', '--others', '--exclude-standard', '-z', '--', '*.md')) {
        $start.ArgumentList.Add($arg)
    }

    $process = [Diagnostics.Process]::Start($start)
    try {
        $output = $process.StandardOutput.ReadToEnd()
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) {
            throw 'git ls-files failed; run the check inside the repository.'
        }
    }
    finally {
        $process.Dispose()
    }

    $files = $output.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)
    return @($files | Where-Object {
        $path = $_
        (Test-Path -LiteralPath (Join-Path $Root $path) -PathType Leaf) -and
        -not @($excludedPrefixes | Where-Object { $path.StartsWith($_, [StringComparison]::Ordinal) }).Count
    })
}

function Get-LinkTargets([string] $FullPath) {
    # Render CommonMark via Markdig so code spans, multi-backtick fences, reference links,
    # angle-bracket targets, and inline HTML attributes are parsed uniformly.
    $html = (ConvertFrom-Markdown -LiteralPath $FullPath).Html
    foreach ($match in [regex]::Matches($html, $htmlAttributePattern)) {
        [System.Net.WebUtility]::HtmlDecode($match.Groups['target'].Value)
    }
}

function Test-IsExternal([string] $Target) {
    return $Target -match '^(?i)https?://'
}

function Test-IsIgnored([string] $Target) {
    # Fragments within the page, other schemes, and template placeholders are not files.
    return $Target.StartsWith('#') -or
        $Target -match '^(?i)(mailto|tel|data|javascript|vscode|ms-[a-z-]+):' -or
        $Target -match '^\{\{|\$\{|^<'
}

function Resolve-InternalTarget([string] $File, [string] $Target) {
    $pathPart = ($Target -split '[?#]', 2)[0]
    if ([string]::IsNullOrEmpty($pathPart)) {
        return $null
    }

    $pathPart = [Uri]::UnescapeDataString($pathPart)
    $baseDirectory = if ($pathPart.StartsWith('/')) { $Root } else { Split-Path -Parent (Join-Path $Root $File) }
    return [IO.Path]::GetFullPath((Join-Path $baseDirectory $pathPart.TrimStart('/')))
}

function Get-ExternalLinkError {
    param(
        [string] $Url,
        [scriptblock] $Request = {
            param([string] $TargetUrl)
            # Some servers reject HEAD; GET is the portable check.
            Invoke-WebRequest -Uri $TargetUrl -Method Get -TimeoutSec $TimeoutSeconds `
                -MaximumRedirection 10 -SkipHttpErrorCheck -UserAgent 'Civitas-link-check'
        },
        [scriptblock] $Delay = { param([int] $Seconds) Start-Sleep -Seconds $Seconds }
    )

    $maximumAttempts = 3
    for ($attempt = 1; $attempt -le $maximumAttempts; $attempt++) {
        try {
            $response = & $Request $Url
            $status = [int] $response.StatusCode
            if ($status -lt 400 -or $status -eq 429) {
                return $null
            }

            $detail = "returned $status"
            if ($status -notin @(408, 500, 502, 503, 504)) {
                return $detail
            }
        }
        catch {
            $detail = "failed: $($_.Exception.Message)"
        }

        if ($attempt -eq $maximumAttempts) {
            return $detail
        }

        Write-Verbose "External link '$Url' $detail; retrying after $attempt second(s)."
        & $Delay $attempt
    }
}

$Root = (Resolve-Path -LiteralPath $Root).Path
$failures = [Collections.Generic.List[string]]::new()
$externalTargets = [Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
$checkedFiles = 0
$checkedLinks = 0

foreach ($file in Get-DocumentationFiles) {
    $checkedFiles++
    $fullPath = Join-Path $Root $file
    foreach ($target in Get-LinkTargets $fullPath) {
        if (Test-IsIgnored $target) {
            continue
        }

        if (Test-IsExternal $target) {
            if (-not $externalTargets.ContainsKey($target)) {
                $externalTargets[$target] = $file
            }

            continue
        }

        $checkedLinks++
        $resolved = Resolve-InternalTarget $file $target
        if ($null -ne $resolved -and -not (Test-Path -LiteralPath $resolved)) {
            $failures.Add("${file}: missing link target '$target'")
        }
    }
}

if ($ListExternalLinks) {
    return @($externalTargets.Keys | Sort-Object)
}

$checkedExternal = 0
if ($IncludeExternal) {
    foreach ($entry in $externalTargets.GetEnumerator()) {
        $checkedExternal++
        $errorDetail = Get-ExternalLinkError $entry.Key
        if ($null -ne $errorDetail) {
            $failures.Add("$($entry.Value): external link '$($entry.Key)' $errorDetail")
        }
    }
}

if ($failures.Count -gt 0) {
    $failures | ForEach-Object { Write-Host $_ }
    throw "$($failures.Count) documentation link(s) are broken."
}

$summary = "Documentation links passed: $checkedLinks internal link(s) across $checkedFiles Markdown file(s)"
if ($IncludeExternal) {
    $summary += " and $checkedExternal external link(s)"
}

Write-Host "$summary checked."
