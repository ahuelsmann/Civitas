using System.Text.Json;
using System.Text.Json.Serialization;

namespace Civitas.Application.Settings;

/// <summary>
/// Thread-safe, atomic JSON file persistence store for <see cref="UserSettings"/> with
/// corruption-resilient fallback to normalized defaults.
/// </summary>
public sealed class JsonFileUserSettingsStore : IUserSettingsStore, IDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private readonly SemaphoreSlim _ioLock = new(1, 1);
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new <see cref="JsonFileUserSettingsStore"/> targeting <paramref name="filePath"/>.
    /// </summary>
    public JsonFileUserSettingsStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = Path.GetFullPath(filePath);
    }

    /// <summary>Gets the full filesystem path managed by this store.</summary>
    public string FilePath { get; }

    /// <inheritdoc />
    public async Task<UserSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(FilePath))
            {
                return UserSettings.Default;
            }

            try
            {
                FileStream stream = new(
                    FilePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    bufferSize: 4096,
                    useAsync: true);
                await using (stream.ConfigureAwait(false))
                {
                    if (stream.Length == 0)
                    {
                        return UserSettings.Default;
                    }

                    UserSettings? loaded = await JsonSerializer
                        .DeserializeAsync<UserSettings>(stream, SerializerOptions, cancellationToken)
                        .ConfigureAwait(false);
                    return loaded?.Normalize() ?? UserSettings.Default;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidDataException or FileNotFoundException or DirectoryNotFoundException)
            {
                return UserSettings.Default;
            }
        }
        finally
        {
            _ioLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task SaveAsync(UserSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        UserSettings normalized = settings.Normalize();

        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        string? tempPath = null;
        try
        {
            string? directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            tempPath = string.Concat(FilePath, ".", Guid.NewGuid().ToString("N"), ".tmp");
            FileStream stream = new(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                useAsync: true);
            await using (stream.ConfigureAwait(false))
            {
                await JsonSerializer
                    .SerializeAsync(stream, normalized, SerializerOptions, cancellationToken)
                    .ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(tempPath, FilePath, overwrite: true);
            tempPath = null;
        }
        finally
        {
            if (tempPath is not null && File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (IOException)
                {
                    // Best-effort cleanup of abandoned temporary settings file.
                }
                catch (UnauthorizedAccessException)
                {
                    // Best-effort cleanup of abandoned temporary settings file.
                }
            }

            _ioLock.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _ioLock.Dispose();
    }
}
