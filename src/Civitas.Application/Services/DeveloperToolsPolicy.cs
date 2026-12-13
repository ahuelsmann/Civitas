namespace Civitas.Application.Services;

/// <summary>
/// Developer-only runtime actions that are enabled in <c>DEBUG</c> builds and strictly disabled in <c>Release</c> builds.
/// </summary>
public enum DeveloperToolAction
{
    ToggleOverlay = 0,
    RegenerateSeed = 1,
    ToggleFog = 2,
    ToggleFigureToolbox = 3,
}

/// <summary>
/// Policy gating access to developer-only overlays, debug cheats, and runtime placement tools.
/// </summary>
public interface IDeveloperToolsPolicy
{
    /// <summary>
    /// Gets a value indicating whether developer tools are enabled.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="action"/> is allowed under the active policy.
    /// </summary>
    bool IsActionAllowed(DeveloperToolAction action);

    /// <summary>
    /// Executes <paramref name="callback"/> when <paramref name="action"/> is allowed; otherwise no-ops and returns <see langword="false"/>.
    /// </summary>
    bool TryExecute(DeveloperToolAction action, Action callback);
}

/// <summary>
/// Default <see cref="IDeveloperToolsPolicy"/> driven by compile-time <c>DEBUG</c> compilation
/// with an injectable flag for deterministic unit testing across Debug and Release builds.
/// </summary>
public sealed class DeveloperToolsPolicy : IDeveloperToolsPolicy
{
    /// <summary>
    /// Gets the compile-time default policy (<see langword="true"/> in <c>DEBUG</c>, <see langword="false"/> in <c>Release</c>).
    /// </summary>
    public static bool CompileTimeDefaultEnabled
    {
        get
        {
#if DEBUG
            return true;
#else
            return false;
#endif
        }
    }

    public DeveloperToolsPolicy()
        : this(CompileTimeDefaultEnabled)
    {
    }

    public DeveloperToolsPolicy(bool isEnabled)
    {
        IsEnabled = isEnabled;
    }

    /// <inheritdoc />
    public bool IsEnabled { get; }

    /// <inheritdoc />
    public bool IsActionAllowed(DeveloperToolAction action)
    {
        if (!Enum.IsDefined(action))
        {
            throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown developer tool action.");
        }

        return IsEnabled;
    }

    /// <inheritdoc />
    public bool TryExecute(DeveloperToolAction action, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (!IsActionAllowed(action))
        {
            return false;
        }

        callback();
        return true;
    }
}
