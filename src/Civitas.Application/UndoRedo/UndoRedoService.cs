using Civitas.Application.Localization;
using Civitas.Core.City;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;

namespace Civitas.Application.UndoRedo;

/// <summary>
/// Wraps a localization resource key inside <see cref="IGameCommand.ActionArgs"/> so it resolves dynamically
/// whenever the active language changes.
/// </summary>
public sealed record LocalizedKeyArg(string Key);

/// <summary>
/// Snapshot of Fog-of-War intel observable by the player (unexplored tile count plus keys of currently visible
/// rival units/settlers/sites) used to prevent scouting-and-undo exploits.
/// </summary>
public sealed record FogIntelObservation(
    int UnexploredTileCount,
    IReadOnlySet<long> VisibleHostileKeys);

/// <summary>
/// Default <see cref="IUndoRedoService"/> managing a bounded command stack, fail-safe execution rollback,
/// live DE/EN action label formatting, and Fog-of-War exploit checkpoints.
/// </summary>
public sealed class UndoRedoService : IUndoRedoService
{
    /// <summary>Default maximum number of undoable commands kept in history.</summary>
    public const int DefaultMaxHistoryDepth = 50;

    private readonly ILocalizationService _localization;
    private readonly List<IGameCommand> _undoStack = [];
    private readonly List<IGameCommand> _redoStack = [];
    private Func<FogIntelObservation>? _fogIntelProvider;

    /// <summary>
    /// Initializes an <see cref="UndoRedoService"/> with <paramref name="localizationService"/>,
    /// bounded capacity <paramref name="maxHistoryDepth"/>, and optional Fog-of-War unexplored tile counter.
    /// </summary>
    public UndoRedoService(
        ILocalizationService localizationService,
        int maxHistoryDepth = DefaultMaxHistoryDepth,
        Func<int>? unexploredTileCountProvider = null)
    {
        ArgumentNullException.ThrowIfNull(localizationService);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxHistoryDepth, 1);

        _localization = localizationService;
        MaxHistoryDepth = maxHistoryDepth;
        SetUnexploredTileCountProvider(unexploredTileCountProvider);
    }

    /// <inheritdoc />
    public int MaxHistoryDepth { get; }

    /// <inheritdoc />
    public bool ClearOnFogReveal { get; set; } = true;

    /// <inheritdoc />
    public bool CanUndo => _undoStack.Count > 0;

    /// <inheritdoc />
    public bool CanRedo => _redoStack.Count > 0;

    /// <inheritdoc />
    public int UndoCount => _undoStack.Count;

    /// <inheritdoc />
    public int RedoCount => _redoStack.Count;

    /// <inheritdoc />
    public string? NextUndoLabel =>
        _undoStack.Count > 0 ? FormatCommandLabel(_undoStack[^1]) : null;

    /// <inheritdoc />
    public string? NextRedoLabel =>
        _redoStack.Count > 0 ? FormatCommandLabel(_redoStack[^1]) : null;

    /// <inheritdoc />
    public event EventHandler? HistoryChanged;

    /// <summary>
    /// Registers or replaces the callback returning the current count of unexplored Fog-of-War tiles.
    /// </summary>
    public void SetUnexploredTileCountProvider(Func<int>? provider) =>
        _fogIntelProvider = provider is null
            ? null
            : () => new FogIntelObservation(provider(), EmptyHostileKeys);

    /// <summary>
    /// Registers or replaces the full Fog-of-War intelligence observation provider tracking both unexplored
    /// tile counts and newly revealed hostile units/settlers/sites under already-explored fog.
    /// </summary>
    public void SetFogIntelObservationProvider(Func<FogIntelObservation>? provider) =>
        _fogIntelProvider = provider;

    /// <inheritdoc />
    public bool Execute(IGameCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        FogIntelObservation? intelBefore = CaptureFogIntelIfGuarded();
        if (!command.Execute())
        {
            return false;
        }

        bool hadRedo = _redoStack.Count > 0;
        _redoStack.Clear();

        if (DidGainProtectedFogIntel(command, intelBefore))
        {
            bool hadUndo = _undoStack.Count > 0;
            _undoStack.Clear();
            if (hadUndo || hadRedo)
            {
                RaiseHistoryChanged();
            }

            return true;
        }

        PushUndo(command);
        RaiseHistoryChanged();
        return true;
    }

    /// <inheritdoc />
    public bool Undo()
    {
        if (_undoStack.Count == 0)
        {
            return false;
        }

        IGameCommand command = _undoStack[^1];
        command.Undo();
        _undoStack.RemoveAt(_undoStack.Count - 1);
        _redoStack.Add(command);
        RaiseHistoryChanged();
        return true;
    }

    /// <inheritdoc />
    public bool Redo()
    {
        if (_redoStack.Count == 0)
        {
            return false;
        }

        IGameCommand command = _redoStack[^1];
        FogIntelObservation? intelBefore = CaptureFogIntelIfGuarded();
        if (!command.Execute())
        {
            return false;
        }

        _redoStack.RemoveAt(_redoStack.Count - 1);
        if (DidGainProtectedFogIntel(command, intelBefore))
        {
            _undoStack.Clear();
            _redoStack.Clear();
            RaiseHistoryChanged();
            return true;
        }

        PushUndo(command);
        RaiseHistoryChanged();
        return true;
    }

    /// <inheritdoc />
    public void Clear(string? reason = null)
    {
        _ = reason;
        if (_undoStack.Count == 0 && _redoStack.Count == 0)
        {
            return;
        }

        _undoStack.Clear();
        _redoStack.Clear();
        RaiseHistoryChanged();
    }

    private static readonly HashSet<long> EmptyHostileKeys = [];

    private FogIntelObservation? CaptureFogIntelIfGuarded() =>
        ClearOnFogReveal && _fogIntelProvider is not null
            ? _fogIntelProvider()
            : null;

    private bool DidGainProtectedFogIntel(IGameCommand command, FogIntelObservation? intelBefore)
    {
        if (!ClearOnFogReveal)
        {
            return false;
        }

        if (command is IFogCheckpointCommand { ForcesCheckpointWhenFogActive: true })
        {
            return true;
        }

        if (intelBefore is null || _fogIntelProvider is null)
        {
            return false;
        }

        FogIntelObservation intelAfter = _fogIntelProvider();
        if (intelAfter.UnexploredTileCount < intelBefore.UnexploredTileCount)
        {
            return true;
        }

        foreach (long key in intelAfter.VisibleHostileKeys)
        {
            if (!intelBefore.VisibleHostileKeys.Contains(key))
            {
                return true;
            }
        }

        return false;
    }

    private void PushUndo(IGameCommand command)
    {
        while (_undoStack.Count >= MaxHistoryDepth)
        {
            _undoStack.RemoveAt(0);
        }

        _undoStack.Add(command);
    }

    private void RaiseHistoryChanged() =>
        HistoryChanged?.Invoke(this, EventArgs.Empty);

    private string FormatCommandLabel(IGameCommand command)
    {
        if (command.ActionArgs.Count == 0)
        {
            return _localization.Get(command.ActionKey);
        }

        var resolvedArgs = new object[command.ActionArgs.Count];
        for (int i = 0; i < command.ActionArgs.Count; i++)
        {
            resolvedArgs[i] = ResolveLocalizedArgument(command.ActionArgs[i]);
        }

        return _localization.Format(command.ActionKey, resolvedArgs);
    }

    private object ResolveLocalizedArgument(object arg) =>
        arg switch
        {
            LocalizedKeyArg keyArg => _localization.Get(keyArg.Key),
            TileImprovementKind improvement => _localization.GetImprovementName(improvement),
            UnitKind unit => _localization.GetUnitName(unit),
            SpecializedSiteKind site => _localization.GetSiteName(site),
            CityZoneKind zone => _localization.GetCityZoneName(zone),
            CityLandmarkKind landmark => _localization.GetCityLandmarkName(landmark),
            TerrainKind terrain => _localization.GetTerrainName(terrain),
            _ => arg,
        };
}
