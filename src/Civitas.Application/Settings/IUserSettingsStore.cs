namespace Civitas.Application.Settings;

/// <summary>
/// Pluggable persistence backend for <see cref="UserSettings"/>.
/// </summary>
public interface IUserSettingsStore
{
    /// <summary>
    /// Loads normalized user settings from the underlying store, returning defaults when missing or corrupt.
    /// </summary>
    Task<UserSettings> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists <paramref name="settings"/> atomically to the underlying store.
    /// </summary>
    Task SaveAsync(UserSettings settings, CancellationToken cancellationToken = default);
}
