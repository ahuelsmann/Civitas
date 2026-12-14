namespace Civitas.Application.Settings;

/// <summary>
/// Deterministic in-memory <see cref="IUserSettingsStore"/> for unit tests and headless execution.
/// </summary>
public sealed class InMemoryUserSettingsStore : IUserSettingsStore
{
    private readonly object _syncRoot = new();
    private UserSettings _stored;
    private int _saveCount;

    /// <summary>
    /// Initializes a new in-memory store seeded with <paramref name="initialSettings"/> or defaults.
    /// </summary>
    public InMemoryUserSettingsStore(UserSettings? initialSettings = null)
    {
        _stored = (initialSettings ?? UserSettings.Default).Normalize();
    }

    /// <summary>Gets the number of completed <see cref="SaveAsync"/> operations.</summary>
    public int SaveCount
    {
        get
        {
            lock (_syncRoot)
            {
                return _saveCount;
            }
        }
    }

    /// <inheritdoc />
    public Task<UserSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_syncRoot)
        {
            return Task.FromResult(_stored.Normalize());
        }
    }

    /// <inheritdoc />
    public Task SaveAsync(UserSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        cancellationToken.ThrowIfCancellationRequested();

        UserSettings normalized = settings.Normalize();
        lock (_syncRoot)
        {
            _stored = normalized;
            _saveCount++;
        }

        return Task.CompletedTask;
    }
}
