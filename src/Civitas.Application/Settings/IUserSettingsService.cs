using System.Diagnostics.CodeAnalysis;

namespace Civitas.Application.Settings;

/// <summary>
/// Central application service managing normalized <see cref="UserSettings"/>,
/// atomic persistence, and change notifications.
/// </summary>
public interface IUserSettingsService
{
    /// <summary>Gets the latest active normalized <see cref="UserSettings"/> snapshot.</summary>
    UserSettings Current { get; }

    /// <summary>Raised whenever <see cref="Current"/> changes as a result of load, save, update, or reset.</summary>
    [SuppressMessage(
        "Design",
        "CA1003:Use generic event handler instances",
        Justification = "Public contract intentionally exposes EventHandler<UserSettings> directly for immutable settings record notifications.")]
    event EventHandler<UserSettings>? SettingsChanged;

    /// <summary>Loads settings from the backing store, normalizing or falling back to defaults.</summary>
    Task<UserSettings> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Normalizes and persists <paramref name="settings"/>, updating <see cref="Current"/>.</summary>
    Task SaveAsync(UserSettings settings, CancellationToken cancellationToken = default);

    /// <summary>Applies <paramref name="updater"/> to <see cref="Current"/>, normalizes, and persists the result.</summary>
    Task<UserSettings> UpdateAsync(Func<UserSettings, UserSettings> updater, CancellationToken cancellationToken = default);

    /// <summary>Restores <see cref="UserSettings.Default"/> and persists them.</summary>
    Task<UserSettings> ResetToDefaultsAsync(CancellationToken cancellationToken = default);
}
