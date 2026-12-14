using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Civitas.Core.Catalogs;

namespace Civitas.Application.Catalogs;

public sealed partial class JsonGameContentCatalogLoader
{
    private string ResolveSafeCatalogDirectory(string catalogDirectory, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(catalogDirectory, paramName);
        EnsureNoTraversalSegments(catalogDirectory, paramName);

        string fullDirectory = NormalizeTrimmedPath(Path.GetFullPath(catalogDirectory));
        ValidateResolvedCatalogDirectory(fullDirectory, paramName, _allowedRootDirectory);
        return fullDirectory;
    }

    private string ResolveSafeSubdirectoryCatalogDirectory(
        string rootDirectory,
        string relativeCatalogDirectory,
        string rootParamName,
        string relativeParamName,
        out string fullRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory, rootParamName);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeCatalogDirectory, relativeParamName);
        EnsureNoTraversalSegments(rootDirectory, rootParamName);
        EnsureNoTraversalSegments(relativeCatalogDirectory, relativeParamName);

        if (Path.IsPathRooted(relativeCatalogDirectory))
        {
            throw new ArgumentException(
                $"Relative catalog path '{relativeCatalogDirectory}' must not be rooted.",
                relativeParamName);
        }

        fullRoot = NormalizeTrimmedPath(Path.GetFullPath(rootDirectory));
        string combined = NormalizeTrimmedPath(Path.GetFullPath(Path.Combine(fullRoot, relativeCatalogDirectory)));
        ValidateResolvedSubdirectoryCatalogDirectory(fullRoot, combined, relativeParamName);
        return combined;
    }

    private void ValidateResolvedCatalogDirectory(string fullDirectory, string paramName, string? trustedRoot)
    {
        if (_allowedRootDirectory is not null)
        {
            EnsureContainedInRoot(fullDirectory, _allowedRootDirectory, paramName);
        }

        EnsureNoDirectoryReparsePointsFromRoot(fullDirectory, paramName, trustedRoot);
    }

    private void ValidateResolvedSubdirectoryCatalogDirectory(string fullRoot, string combined, string relativeParamName)
    {
        EnsureContainedInRoot(combined, fullRoot, relativeParamName);
        if (_allowedRootDirectory is not null)
        {
            EnsureContainedInRoot(combined, _allowedRootDirectory, relativeParamName);
        }

        EnsureNoDirectoryReparsePointsFromRoot(combined, relativeParamName, _allowedRootDirectory ?? fullRoot);
    }

    private string ResolveSafeFilePath(string fullDirectory, string fileName)
    {
        EnsureNoTraversalSegments(fileName, nameof(fileName));
        string fullFilePath = Path.GetFullPath(Path.Combine(fullDirectory, fileName));
        EnsureContainedInRoot(fullFilePath, fullDirectory, nameof(fileName));

        if (_allowedRootDirectory is not null)
        {
            EnsureContainedInRoot(fullFilePath, _allowedRootDirectory, nameof(fileName));
        }

        try
        {
            FileAttributes attrs = File.GetAttributes(fullFilePath);
            if ((attrs & FileAttributes.ReparsePoint) != 0)
            {
                throw new ArgumentException(
                    $"Catalog file '{fullFilePath}' must not be a symbolic link or reparse point.",
                    nameof(fileName));
            }
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // Missing optional files are handled by TryProbeFileExists / Save.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new GameContentCatalogValidationException([$"Failed to inspect catalog file '{fileName}': {ex.Message}"]);
        }

        return fullFilePath;
    }

    private static void EnsureNoDirectoryReparsePointsFromRoot(
        string targetFullPath,
        string paramName,
        string? trustedRootPath)
    {
        string normalizedTarget = NormalizeTrimmedPath(Path.GetFullPath(targetFullPath));
        string? normalizedRoot = string.IsNullOrEmpty(trustedRootPath)
            ? null
            : NormalizeTrimmedPath(Path.GetFullPath(trustedRootPath));

        string walkStart = normalizedRoot ?? NormalizeTrimmedPath(Path.GetPathRoot(normalizedTarget) ?? string.Empty);
        if (!string.IsNullOrEmpty(walkStart))
        {
            EnsureDirectoryComponentNotReparsePoint(walkStart, paramName);

            string relative = Path.GetRelativePath(walkStart, normalizedTarget);
            if (!string.Equals(relative, ".", StringComparison.Ordinal))
            {
                string current = walkStart;
                string[] segments = relative.Split(
                    [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                    StringSplitOptions.RemoveEmptyEntries);
                foreach (string segment in segments)
                {
                    current = Path.Combine(current, segment);
                    EnsureDirectoryComponentNotReparsePoint(current, paramName);
                }
            }
        }

        // Also check the exact candidate spelling along targetFullPath down to normalizedRoot (or path root).
        string stopBoundary = normalizedRoot ?? NormalizeTrimmedPath(Path.GetPathRoot(normalizedTarget) ?? string.Empty);
        string candidateWalk = normalizedTarget;
        while (!string.IsNullOrEmpty(candidateWalk))
        {
            EnsureDirectoryComponentNotReparsePoint(candidateWalk, paramName);

            if (string.Equals(candidateWalk, stopBoundary, StringComparison.Ordinal))
            {
                break;
            }

            string? parent = Path.GetDirectoryName(candidateWalk);
            if (string.IsNullOrEmpty(parent))
            {
                break;
            }

            string normalizedParent = NormalizeTrimmedPath(parent);
            if (string.Equals(normalizedParent, candidateWalk, StringComparison.Ordinal))
            {
                break;
            }

            candidateWalk = normalizedParent;
        }
    }

    private static void EnsureDirectoryComponentNotReparsePoint(string directoryPath, string paramName)
    {
        try
        {
            FileAttributes attributes = File.GetAttributes(directoryPath);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new ArgumentException(
                    $"Catalog directory '{directoryPath}' must not be a symbolic link or junction.",
                    paramName);
            }
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // Non-existent subdirectories are expected prior to Save/Load existence checks.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ArgumentException(
                $"Catalog directory '{directoryPath}' could not be verified: {ex.Message}",
                paramName,
                ex);
        }
    }

    private static void EnsureNoTraversalSegments(string path, string paramName)
    {
        string[] segments = path.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        foreach (string segment in segments)
        {
            if (string.Equals(segment, "..", StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"Catalog path '{path}' must not contain parent directory traversal ('..') segments.",
                    paramName);
            }
        }
    }

    private static void EnsureContainedInRoot(string candidateFullPath, string rootFullPath, string paramName)
    {
        string relative = Path.GetRelativePath(rootFullPath, candidateFullPath);
        if (Path.IsPathRooted(relative) ||
            string.Equals(relative, "..", StringComparison.Ordinal) ||
            relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
            relative.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Catalog path '{candidateFullPath}' escapes allowed catalog root '{rootFullPath}'.",
                paramName);
        }

        string normalizedCandidate = Path.TrimEndingDirectorySeparator(NormalizeDriveRoot(candidateFullPath));
        string normalizedRoot = Path.TrimEndingDirectorySeparator(NormalizeDriveRoot(rootFullPath));
        string rootWithSep = normalizedRoot.EndsWith(Path.DirectorySeparatorChar)
            ? normalizedRoot
            : normalizedRoot + Path.DirectorySeparatorChar;
        if (!string.Equals(normalizedCandidate, normalizedRoot, StringComparison.Ordinal) &&
            !normalizedCandidate.StartsWith(rootWithSep, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Catalog path '{candidateFullPath}' escapes allowed catalog root '{rootFullPath}'.",
                paramName);
        }
    }

    private static void TryDeleteBestEffort(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            FileAttributes attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            }

            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Temp/post-commit cleanup is best-effort so Save preserves original error or committed catalog.
        }
    }

    internal static string ResolveCanonicalLockDirectory(string fullDirectory) =>
        ResolveCanonicalLockDirectory(fullDirectory, TryResolveWindowsDriveRoot);

    internal static string ResolveCanonicalLockDirectory(
        string fullDirectory,
        Func<string, string?> driveRootResolver)
    {
        string current = ResolveMappedDrivePrefix(
            Path.TrimEndingDirectorySeparator(NormalizeDriveRoot(Path.GetFullPath(fullDirectory))),
            driveRootResolver);
        for (int hop = 0; hop < 16; hop++)
        {
            string? previous = current;
            if (TryResolveFirstDirectoryLink(current, out string next))
            {
                current = ResolveMappedDrivePrefix(next, driveRootResolver);
            }
            else
            {
                break;
            }

            if (string.Equals(current, previous, StringComparison.Ordinal))
            {
                break;
            }
        }

        return Path.TrimEndingDirectorySeparator(NormalizeDriveRoot(current));
    }

    private static string ResolveMappedDrivePrefix(string normalizedFullPath, Func<string, string?> driveRootResolver)
    {
        if (!OperatingSystem.IsWindows())
        {
            return normalizedFullPath;
        }

        string current = normalizedFullPath;
        for (int hop = 0; hop < 8; hop++)
        {
            if (current.Length < 2 || current[1] != ':' || !char.IsAsciiLetter(current[0]))
            {
                break;
            }

            string driveName = string.Concat(char.ToUpperInvariant(current[0]).ToString(), ":");
            string? mappedRoot = driveRootResolver(driveName);
            if (string.IsNullOrWhiteSpace(mappedRoot))
            {
                break;
            }

            string normalizedTarget = Path.TrimEndingDirectorySeparator(NormalizeDriveRoot(mappedRoot));
            string remainder = current.Length > 2
                ? current[2..].TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                : string.Empty;
            string rebased = string.IsNullOrEmpty(remainder)
                ? normalizedTarget
                : Path.Combine(normalizedTarget, remainder);
            string next = Path.TrimEndingDirectorySeparator(NormalizeDriveRoot(Path.GetFullPath(rebased)));
            if (string.Equals(next, current, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            current = next;
        }

        return current;
    }

    private static string? TryResolveWindowsDriveRoot(string driveName)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var dosBuffer = new char[4096];
        int dosLength = NativeMethods.QueryDosDevice(driveName, dosBuffer, dosBuffer.Length);
        if (dosLength == 0 && Marshal.GetLastWin32Error() == 122)
        {
            dosBuffer = new char[32768];
            dosLength = NativeMethods.QueryDosDevice(driveName, dosBuffer, dosBuffer.Length);
        }

        if (dosLength > 0 &&
            TryParseDosDeviceSubstTarget(dosBuffer.AsSpan(0, dosLength), out string? substTarget))
        {
            return substTarget;
        }

        int remoteLength = 1024;
        var remoteBuffer = new char[remoteLength];
        int status = NativeMethods.WNetGetConnection(driveName, remoteBuffer, ref remoteLength);
        if (status == 234 && remoteLength > 0)
        {
            remoteBuffer = new char[remoteLength];
            status = NativeMethods.WNetGetConnection(driveName, remoteBuffer, ref remoteLength);
        }

        if (status == 0)
        {
            int nullIndex = Array.IndexOf(remoteBuffer, '\0');
            string remote = (nullIndex >= 0 ? remoteBuffer.AsSpan(0, nullIndex) : remoteBuffer.AsSpan()).ToString();
            if (remote.StartsWith(@"\\", StringComparison.Ordinal))
            {
                return remote;
            }
        }

        return null;
    }

    internal static bool TryParseDosDeviceSubstTarget(
        ReadOnlySpan<char> dosTargetBuffer,
        [NotNullWhen(true)] out string? targetPath)
    {
        int nullIndex = dosTargetBuffer.IndexOf('\0');
        ReadOnlySpan<char> firstEntry = nullIndex >= 0 ? dosTargetBuffer[..nullIndex] : dosTargetBuffer;
        if (firstEntry.StartsWith(@"\??\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            targetPath = string.Concat(@"\\", firstEntry[@"\??\UNC\".Length..]);
            return targetPath.Length > 2;
        }

        if (firstEntry.StartsWith(@"\??\", StringComparison.Ordinal) &&
            firstEntry.Length >= 6 &&
            firstEntry[5] == ':')
        {
            targetPath = firstEntry[4..].ToString();
            return true;
        }

        targetPath = null;
        return false;
    }

    private static class NativeMethods
    {
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [SuppressMessage("Interoperability", "SYSLIB1054:Use 'LibraryImportAttribute' instead of 'DllImportAttribute' to generate P/Invoke marshalling code at compile time", Justification = "Managed Civitas.Application avoids unsafe code blocks required by LibraryImport source generation.")]
        [DllImport("kernel32.dll", EntryPoint = "QueryDosDeviceW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        internal static extern int QueryDosDevice(string lpDeviceName, [Out] char[] lpTargetPath, int ucchMax);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [SuppressMessage("Interoperability", "SYSLIB1054:Use 'LibraryImportAttribute' instead of 'DllImportAttribute' to generate P/Invoke marshalling code at compile time", Justification = "Managed Civitas.Application avoids unsafe code blocks required by LibraryImport source generation.")]
        [DllImport("mpr.dll", EntryPoint = "WNetGetConnectionW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern int WNetGetConnection(string lpLocalName, [Out] char[] lpRemoteName, ref int lpnLength);
    }

    private static bool TryResolveFirstDirectoryLink(string fullDirectory, out string resolvedFullPath)
    {
        string normalized = Path.TrimEndingDirectorySeparator(NormalizeDriveRoot(Path.GetFullPath(fullDirectory)));
        string? root = Path.GetPathRoot(normalized);
        if (string.IsNullOrEmpty(root))
        {
            resolvedFullPath = normalized;
            return false;
        }

        string relative = Path.GetRelativePath(root, normalized);
        if (string.Equals(relative, ".", StringComparison.Ordinal))
        {
            resolvedFullPath = normalized;
            return false;
        }

        string current = root;
        string[] segments = relative.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < segments.Length; i++)
        {
            current = Path.Combine(current, segments[i]);
            if (!Directory.Exists(current))
            {
                continue;
            }

            try
            {
                FileSystemInfo? target = Directory.ResolveLinkTarget(current, returnFinalTarget: true);
                if (target is not null)
                {
                    string rebased = NormalizeDriveRoot(Path.GetFullPath(target.FullName));
                    for (int j = i + 1; j < segments.Length; j++)
                    {
                        rebased = Path.Combine(rebased, segments[j]);
                    }

                    resolvedFullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rebased));
                    return !string.Equals(resolvedFullPath, normalized, StringComparison.Ordinal);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Preserve normalized segment when link inspection is restricted.
            }
        }

        resolvedFullPath = normalized;
        return false;
    }

    private static string NormalizeTrimmedPath(string fullPath) =>
        Path.TrimEndingDirectorySeparator(NormalizeDriveRoot(fullPath));

    private static string NormalizeDriveRoot(string fullPath)
    {
        if (OperatingSystem.IsWindows())
        {
            if (fullPath.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
            {
                fullPath = @"\\" + fullPath[@"\\?\UNC\".Length..];
            }
            else if ((fullPath.StartsWith(@"\\?\", StringComparison.Ordinal) ||
                      fullPath.StartsWith(@"\\.\", StringComparison.Ordinal)) &&
                     fullPath.Length >= 6 &&
                     fullPath[5] == ':')
            {
                fullPath = fullPath[4..];
            }

            if (fullPath.Length >= 2 && fullPath[1] == ':')
            {
                return string.Concat(char.ToUpperInvariant(fullPath[0]).ToString(), fullPath.AsSpan(1));
            }
        }

        return fullPath;
    }

    private sealed class AsyncDirectoryGate
    {
        private readonly Lock _sync = new();
        private readonly Queue<TaskCompletionSource> _waiters = new();
        private bool _held;

        public void Enter()
        {
            TaskCompletionSource? waiter;
            lock (_sync)
            {
                if (!_held)
                {
                    _held = true;
                    return;
                }

                waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _waiters.Enqueue(waiter);
            }

            waiter.Task.GetAwaiter().GetResult();
        }

        public async ValueTask EnterAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TaskCompletionSource? waiter;
            lock (_sync)
            {
                if (!_held)
                {
                    _held = true;
                    return;
                }

                waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _waiters.Enqueue(waiter);
            }

            using CancellationTokenRegistration ctr = cancellationToken.Register(
                static state => ((TaskCompletionSource)state!).TrySetCanceled(),
                waiter);
            await waiter.Task.ConfigureAwait(false);
        }

        public void Exit()
        {
            lock (_sync)
            {
                while (_waiters.Count > 0)
                {
                    TaskCompletionSource next = _waiters.Dequeue();
                    if (next.TrySetResult())
                    {
                        return;
                    }
                }

                _held = false;
            }
        }
    }
}
