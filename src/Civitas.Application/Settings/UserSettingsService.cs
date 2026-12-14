namespace Civitas.Application.Settings;

/// <summary>
/// Thread-safe default <see cref="IUserSettingsService"/> coordinating <see cref="IUserSettingsStore"/>
/// reads/writes with strict post-lock commit-order change notifications.
/// </summary>
public sealed class UserSettingsService : IUserSettingsService, IDisposable
{
    private const int MaxSyncRecoveryDepth = 8;

    private readonly IUserSettingsStore _store;
    private readonly SemaphoreSlim _operationLock = new(1, 1);
    private readonly object _currentSync = new();
    private readonly object _notificationSync = new();
    private readonly Dictionary<long, UserSettings?> _readyCommits = [];
    private long _nextCommitSequence;
    private long _nextDispatchSequence;
    private bool _isDispatchingNotifications;
    private UserSettings _current;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new <see cref="UserSettingsService"/> backed by <paramref name="store"/>.
    /// </summary>
    public UserSettingsService(IUserSettingsStore store, UserSettings? initialSettings = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _current = (initialSettings ?? UserSettings.Default).Normalize();
    }

    /// <inheritdoc />
    public UserSettings Current
    {
        get
        {
            lock (_currentSync)
            {
                return _current;
            }
        }
    }

    /// <inheritdoc />
    public event EventHandler<UserSettings>? SettingsChanged;

    /// <inheritdoc />
    public async Task<UserSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        UserSettings loaded;
        long? commitSeq = null;
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            loaded = (await _store.LoadAsync(cancellationToken).ConfigureAwait(false)).Normalize();
            if (UpdateCurrentIfChanged(loaded))
            {
                commitSeq = ReserveCommitSequence();
            }
        }
        finally
        {
            _operationLock.Release();
        }

        if (commitSeq.HasValue)
        {
            PublishCommittedSnapshot(commitSeq.Value, loaded);
        }

        return loaded;
    }

    /// <inheritdoc />
    public async Task SaveAsync(UserSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        UserSettings normalized = settings.Normalize();
        long? commitSeq = null;
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _store.SaveAsync(normalized, cancellationToken).ConfigureAwait(false);
            if (UpdateCurrentIfChanged(normalized))
            {
                commitSeq = ReserveCommitSequence();
            }
        }
        finally
        {
            _operationLock.Release();
        }

        if (commitSeq.HasValue)
        {
            PublishCommittedSnapshot(commitSeq.Value, normalized);
        }
    }

    /// <inheritdoc />
    public async Task<UserSettings> UpdateAsync(
        Func<UserSettings, UserSettings> updater,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updater);
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        UserSettings normalized;
        long? commitSeq = null;
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            UserSettings snapshot = Current;
            UserSettings? updated = updater(snapshot);
            if (updated is null)
            {
                throw new InvalidOperationException("Settings updater delegate returned null.");
            }

            normalized = updated.Normalize();
            if (Equals(snapshot, normalized))
            {
                return normalized;
            }

            await _store.SaveAsync(normalized, cancellationToken).ConfigureAwait(false);
            if (UpdateCurrentIfChanged(normalized))
            {
                commitSeq = ReserveCommitSequence();
            }
        }
        finally
        {
            _operationLock.Release();
        }

        if (commitSeq.HasValue)
        {
            PublishCommittedSnapshot(commitSeq.Value, normalized);
        }

        return normalized;
    }

    /// <inheritdoc />
    public async Task<UserSettings> ResetToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        UserSettings defaults = UserSettings.Default;
        long? commitSeq = null;
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _store.SaveAsync(defaults, cancellationToken).ConfigureAwait(false);
            if (UpdateCurrentIfChanged(defaults))
            {
                commitSeq = ReserveCommitSequence();
            }
        }
        finally
        {
            _operationLock.Release();
        }

        if (commitSeq.HasValue)
        {
            PublishCommittedSnapshot(commitSeq.Value, defaults);
        }

        return defaults;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _operationLock.Dispose();
        if (_store is IDisposable disposableStore)
        {
            disposableStore.Dispose();
        }
    }

    private bool UpdateCurrentIfChanged(UserSettings next)
    {
        lock (_currentSync)
        {
            if (Equals(_current, next))
            {
                return false;
            }

            _current = next;
            return true;
        }
    }

    private long ReserveCommitSequence()
    {
        lock (_notificationSync)
        {
            return _nextCommitSequence++;
        }
    }

    private void PublishCommittedSnapshot(long sequence, UserSettings snapshot)
    {
        lock (_notificationSync)
        {
            _readyCommits[sequence] = snapshot;
            if (_isDispatchingNotifications)
            {
                return;
            }

            _isDispatchingNotifications = true;
        }

        DrainWithFullRecovery(recoveryDepth: 0);
    }

    private void DrainReadyCommits()
    {
        while (true)
        {
            UserSettings? next;
            lock (_notificationSync)
            {
                if (!_readyCommits.Remove(_nextDispatchSequence, out next))
                {
                    _isDispatchingNotifications = false;
                    return;
                }

                _nextDispatchSequence++;
            }

            if (next is not null)
            {
                SettingsChanged?.Invoke(this, next);
            }
        }
    }

    private void DrainWithFullRecovery(int recoveryDepth)
    {
        bool drainedCleanly = false;
        try
        {
            DrainReadyCommits();
            drainedCleanly = true;
        }
        finally
        {
            if (!drainedCleanly)
            {
                bool hasMore;
                lock (_notificationSync)
                {
                    hasMore = _readyCommits.ContainsKey(_nextDispatchSequence);
                    if (!hasMore)
                    {
                        _isDispatchingNotifications = false;
                    }
                }

                if (hasMore)
                {
                    // Still sole owner; bound synchronous recursion depth so consecutive throws cannot overflow the stack.
                    if (recoveryDepth < MaxSyncRecoveryDepth)
                    {
                        DrainWithFullRecovery(recoveryDepth + 1);
                    }
                    else
                    {
                        _ = Task.Run(() => DrainWithFullRecovery(0));
                    }
                }
            }
        }
    }
}
