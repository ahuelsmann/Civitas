[CmdletBinding()]
param(
    [string] $RepositoryRoot = (Split-Path -Parent $PSScriptRoot),
    [string[]] $Path = @(),
    [switch] $Staged,
    [switch] $Fix
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($Staged -and $Fix) {
    throw 'Fix files explicitly, review them, and stage them again; -Staged cannot be combined with -Fix.'
}

if ($Staged -and $Path.Count -gt 0) {
    throw 'Choose either -Staged or -Path.'
}

$RepositoryRoot = [IO.Path]::GetFullPath((Resolve-Path -LiteralPath $RepositoryRoot).Path)
$rootPrefix = $RepositoryRoot.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) +
    [IO.Path]::DirectorySeparatorChar

function Invoke-GitText([string[]] $Arguments) {
    $start = [Diagnostics.ProcessStartInfo]::new('git')
    $start.WorkingDirectory = $RepositoryRoot
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.StandardOutputEncoding = [Text.Encoding]::UTF8
    foreach ($argument in $Arguments) { $start.ArgumentList.Add($argument) }

    $process = [Diagnostics.Process]::Start($start)
    try {
        $output = $process.StandardOutput.ReadToEnd()
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) {
            throw "git $($Arguments[0]) failed with exit code $($process.ExitCode)."
        }

        return $output
    }
    finally {
        $process.Dispose()
    }
}

function Test-PathContainsReparsePoint([string] $CandidatePath) {
    $full = [IO.Path]::GetFullPath($CandidatePath)
    if (-not $full.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        return $true
    }

    $current = $full
    while ($current.Length -gt $RepositoryRoot.Length) {
        if (Test-Path -LiteralPath $current) {
            $item = Get-Item -LiteralPath $current -Force
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                return $true
            }
        }

        $parent = Split-Path -Parent $current
        if ([string]::IsNullOrEmpty($parent) -or $parent -eq $current) {
            break
        }

        $current = $parent
    }

    return $false
}

$latin1 = [Text.Encoding]::GetEncoding(28591)
$failures = [Collections.Generic.List[string]]::new()
$checked = 0
$fixed = 0

if ($Staged) {
    # Validate staged index blobs directly; Git stores text blobs as LF in the index regardless of working-tree eol.
    $stagedNames = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $names = Invoke-GitText @('diff', '--cached', '--name-only', '--diff-filter=ACMRT', '-z')
    foreach ($name in $names.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)) {
        [void] $stagedNames.Add($name)
    }

    if ($stagedNames.Count -gt 0) {
        $entries = Invoke-GitText @('ls-files', '--cached', '--eol', '-z')
        foreach ($entry in $entries.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)) {
            if ($entry -notmatch '^i/(?<index>\S*)\s+w/(?<working>\S*)\s+attr/(?<attributes>[^\t]*)\t(?<name>[\s\S]+)$') {
                throw 'Unexpected git ls-files --eol output.'
            }

            $name = $Matches.name
            if (-not $stagedNames.Contains($name)) { continue }

            $index = $Matches.index
            $attributes = $Matches.attributes
            if ($attributes -match '(^|\s)-text(\s|$)' -or $index -eq '-text') { continue }

            $checked++
            if ($index -in @('mixed', 'cr')) {
                $failures.Add("$name (index: $index; normalize and stage again)")
                continue
            }

            if ($attributes -match '(^|\s)(?:text(?:=auto)?|eol=(?:lf|crlf))(\s|$)' -and
                $index -notin @('', 'none', 'lf')) {
                $failures.Add("$name (index: $index; expected normalized lf in Git index)")
            }
        }
    }
}
else {
    # NUL-delimited Git output preserves spaces, tabs, Unicode, and newlines in filenames.
    $arguments = @('ls-files', '--cached', '--others', '--exclude-standard', '--eol', '-z', '--') + $Path
    $entries = Invoke-GitText $arguments

    foreach ($entry in $entries.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)) {
        if ($entry -notmatch '^i/(?<index>\S*)\s+w/(?<working>\S*)\s+attr/(?<attributes>[^\t]*)\t(?<name>[\s\S]+)$') {
            throw 'Unexpected git ls-files --eol output.'
        }

        $name = $Matches.name
        $working = $Matches.working
        $attributes = $Matches.attributes

        # Git classifies binary and UTF-16/NUL-containing files as -text; never rewrite them.
        if ($attributes -match '(^|\s)-text(\s|$)' -or $working -eq '-text') { continue }

        $absolutePath = [IO.Path]::GetFullPath((Join-Path $RepositoryRoot $name))
        if (Test-PathContainsReparsePoint $absolutePath) { continue }
        if (-not (Test-Path -LiteralPath $absolutePath -PathType Leaf)) { continue }

        $checked++
        $hasDeclaredEol = $attributes -match '(^|\s)eol=(lf|crlf)(\s|$)'
        $expected = if ($hasDeclaredEol) { $Matches[2] } else { $null }

        if ($null -eq $expected) {
            if ($working -in @('mixed', 'cr')) {
                $failures.Add("$name (working directory: $working; mixed or lone CR line endings)")
            }

            continue
        }

        if ($working -in @('', 'none', $expected)) { continue }

        if (-not $Fix) {
            $failures.Add("$name (working directory: $working; expected $expected)")
            continue
        }

        # ISO-8859-1 preserves every byte 1:1 while rewriting only CR/LF line-ending bytes.
        $bytes = [IO.File]::ReadAllBytes($absolutePath)
        $text = $latin1.GetString($bytes)
        $normalized = $text.Replace("`r`n", "`n").Replace("`r", "`n")
        if ($expected -eq 'crlf') {
            $normalized = $normalized.Replace("`n", "`r`n")
        }

        [IO.File]::WriteAllBytes($absolutePath, $latin1.GetBytes($normalized))
        $fixed++
        Write-Host "Normalized: $name ($expected)"
    }

    if ($Path.Count -gt 0 -and $checked -eq 0) {
        throw 'No text files matched -Path; check the paths and Git ignore rules.'
    }
}

if ($failures.Count -gt 0) {
    foreach ($failure in $failures) {
        Write-Host "Invalid line endings: $failure"
    }

    Write-Host 'Run ./scripts/Test-LineEndings.ps1 -Path <paths> -Fix, review, and stage the files again.'
    exit 1
}

Write-Host "Line endings passed: $checked text files checked; $fixed normalized."
exit 0
