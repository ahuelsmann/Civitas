using Civitas.Application.Services;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;

namespace Civitas.Application.UndoRedo;

/// <summary>
/// Optional marker implemented by commands that can force a Fog-of-War checkpoint when Fog is enabled
/// (for example espionage recon that inspects already-explored tiles).
/// </summary>
public interface IFogCheckpointCommand
{
    /// <summary>Gets whether executing this command should clear history whenever Fog-of-War is enabled.</summary>
    bool ForcesCheckpointWhenFogActive { get; }
}

/// <summary>
/// Base class for deterministic snapshot-backed reversible commands operating on a <see cref="PlanetTurnSession"/>.
/// Guarantees fail-safe rollback when execution fails or throws, and exact state restoration on Undo/Redo.
/// </summary>
public abstract class SnapshotPlanetCommand : IGameCommand
{
    private PlanetTurnSessionSnapshot? _beforeSnapshot;
    private PlanetTurnSessionSnapshot? _afterSnapshot;

    /// <summary>
    /// Initializes a <see cref="SnapshotPlanetCommand"/> targeting <paramref name="session"/>.
    /// </summary>
    protected SnapshotPlanetCommand(
        PlanetTurnSession session,
        string actionKey,
        params object[] actionArgs)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(actionKey);

        Session = session;
        ActionKey = actionKey;
        ActionArgs = actionArgs is { Length: > 0 } ? Array.AsReadOnly(actionArgs) : [];
    }

    /// <inheritdoc />
    public string ActionKey { get; }

    /// <inheritdoc />
    public IReadOnlyList<object> ActionArgs { get; }

    /// <summary>Gets the target <see cref="PlanetTurnSession"/> mutated by this command.</summary>
    protected PlanetTurnSession Session { get; }

    /// <inheritdoc />
    public bool Execute()
    {
        if (_afterSnapshot is not null)
        {
            Session.RestoreUndoSnapshot(_afterSnapshot);
            OnSnapshotRestored(isUndo: false);
            return true;
        }

        PlanetTurnSessionSnapshot before = Session.CaptureUndoSnapshot();
        bool succeeded;
        try
        {
            succeeded = ExecuteCore();
        }
        catch
        {
            Session.RestoreUndoSnapshot(before, preserveLastUnitActionResult: true);
            throw;
        }

        if (!succeeded)
        {
            Session.RestoreUndoSnapshot(before, preserveLastUnitActionResult: true);
            return false;
        }

        _beforeSnapshot = before;
        _afterSnapshot = Session.CaptureUndoSnapshot();
        return true;
    }

    /// <inheritdoc />
    public void Undo()
    {
        if (_beforeSnapshot is null)
        {
            return;
        }

        Session.RestoreUndoSnapshot(_beforeSnapshot);
        OnSnapshotRestored(isUndo: true);
    }

    /// <summary>Executes the underlying planetary mutation on first invocation.</summary>
    protected abstract bool ExecuteCore();

    /// <summary>Optional hook invoked after <see cref="Undo"/> or Redo restores a captured snapshot.</summary>
    protected virtual void OnSnapshotRestored(bool isUndo)
    {
    }
}

/// <summary>Reversible command moving a planetary unit along a validated path.</summary>
public sealed class MoveUnitCommand : SnapshotPlanetCommand
{
    private readonly int _unitId;
    private readonly IReadOnlyList<HexCoord> _steps;

    public MoveUnitCommand(PlanetTurnSession session, int unitId, IReadOnlyList<HexCoord> steps)
        : base(session, "undo.action.move_unit")
    {
        ArgumentNullException.ThrowIfNull(steps);
        _unitId = unitId;
        _steps = [.. steps];
    }

    protected override bool ExecuteCore() =>
        Session.TryMoveUnitAlongPath(_unitId, _steps);
}

/// <summary>Reversible command founding a Pioneer Camp via a Settler unit or session Settler.</summary>
public sealed class SettleCommand : SnapshotPlanetCommand
{
    private readonly int? _settlerUnitId;

    public SettleCommand(PlanetTurnSession session, int? settlerUnitId = null)
        : base(session, "undo.action.settle")
    {
        _settlerUnitId = settlerUnitId;
    }

    protected override bool ExecuteCore() =>
        _settlerUnitId.HasValue
            ? Session.TryExecuteUnitAction(_settlerUnitId.Value, UnitActionKind.FoundSettlement)
            : Session.TrySettle();
}

/// <summary>Reversible command upgrading a Pioneer Camp to a City or upgrading a specialized site.</summary>
public sealed class UpgradeSettlementCommand : SnapshotPlanetCommand
{
    private readonly HexCoord _targetCoord;
    private readonly bool _isSpecializedSite;

    public UpgradeSettlementCommand(PlanetTurnSession session, HexCoord targetCoord, bool isSpecializedSite)
        : base(session, "undo.action.upgrade_settlement")
    {
        _targetCoord = targetCoord;
        _isSpecializedSite = isSpecializedSite;
    }

    protected override bool ExecuteCore() =>
        _isSpecializedSite
            ? Session.TryUpgradeSpecializedSite(_targetCoord)
            : Session.TryUpgradeSettlementStage(_targetCoord);
}

/// <summary>Reversible command executing a specialized <see cref="UnitActionKind"/> on a planetary unit.</summary>
public sealed class PlanetUnitActionCommand : SnapshotPlanetCommand, IFogCheckpointCommand
{
    private readonly int _unitId;
    private readonly UnitActionKind _actionKind;
    private readonly HexCoord? _targetCoord;

    public PlanetUnitActionCommand(
        PlanetTurnSession session,
        int unitId,
        UnitActionKind actionKind,
        HexCoord? targetCoord = null,
        TileImprovementKind? improvementKind = null)
        : base(
            session,
            ResolveActionKey(actionKind, improvementKind),
            ResolveActionArgs(actionKind, improvementKind))
    {
        _unitId = unitId;
        _actionKind = actionKind;
        _targetCoord = targetCoord;
    }

    /// <inheritdoc />
    public bool ForcesCheckpointWhenFogActive => _actionKind == UnitActionKind.ReconEspionage;

    protected override bool ExecuteCore() =>
        Session.TryExecuteUnitAction(_unitId, _actionKind, _targetCoord);

    private static string ResolveActionKey(UnitActionKind actionKind, TileImprovementKind? improvementKind) =>
        actionKind switch
        {
            UnitActionKind.BuildRoad => "undo.action.build_road",
            UnitActionKind.BuildImprovement when improvementKind is { } kind && kind != TileImprovementKind.None
                => "undo.action.build_improvement",
            UnitActionKind.BuildImprovement => "undo.action.build_improvement_generic",
            UnitActionKind.Terraform => "undo.action.terraform",
            UnitActionKind.Fortify => "undo.action.fortify",
            UnitActionKind.PatrolBorder => "undo.action.patrol_border",
            UnitActionKind.CounterIntelligence => "undo.action.counter_intel",
            UnitActionKind.ReconEspionage => "undo.action.recon",
            UnitActionKind.SurveyArea => "undo.action.survey_area",
            UnitActionKind.ChartWaters => "undo.action.chart_waters",
            UnitActionKind.DiplomaticMission => "undo.action.diplomatic_mission",
            UnitActionKind.AerialRecon => "undo.action.aerial_recon",
            UnitActionKind.Attack => "undo.action.attack",
            UnitActionKind.FoundSettlement => "undo.action.settle",
            _ => "undo.action.move_unit",
        };

    private static object[] ResolveActionArgs(UnitActionKind actionKind, TileImprovementKind? improvementKind) =>
        actionKind == UnitActionKind.BuildImprovement &&
        improvementKind is { } kind &&
        kind != TileImprovementKind.None
            ? [kind]
            : [];
}

/// <summary>Reversible command establishing a specialized planetary site.</summary>
public sealed class EstablishSpecializedSiteCommand : SnapshotPlanetCommand
{
    private readonly HexCoord _targetCoord;
    private readonly SpecializedSiteKind _kind;
    private readonly string? _name;

    public EstablishSpecializedSiteCommand(
        PlanetTurnSession session,
        HexCoord targetCoord,
        SpecializedSiteKind kind,
        string? name = null)
        : base(session, "undo.action.build_site", kind)
    {
        _targetCoord = targetCoord;
        _kind = kind;
        _name = name;
    }

    protected override bool ExecuteCore() =>
        Session.TryEstablishSpecializedSite(_targetCoord, _kind, _name);
}

/// <summary>Reversible command recruiting a new planetary unit at a valid spawn coordinate.</summary>
public sealed class RecruitUnitCommand : SnapshotPlanetCommand
{
    private readonly UnitKind _kind;
    private readonly string? _catalogUnitId;
    private readonly HexCoord _spawnCoord;

    public RecruitUnitCommand(PlanetTurnSession session, UnitKind kind, HexCoord spawnCoord, string? catalogUnitId = null)
        : base(session, "undo.action.recruit_unit", kind)
    {
        _kind = kind;
        _catalogUnitId = catalogUnitId;
        _spawnCoord = spawnCoord;
    }

    /// <summary>Gets the recruited unit created by the initial execution, if it succeeded.</summary>
    public PlanetaryUnitState? RecruitedUnit { get; private set; }

    protected override bool ExecuteCore()
    {
        RecruitedUnit = !string.IsNullOrWhiteSpace(_catalogUnitId)
            ? Session.RecruitUnitByCatalogId(_catalogUnitId, _spawnCoord)
            : Session.RecruitUnit(_kind, _spawnCoord);
        return RecruitedUnit is not null;
    }
}

/// <summary>Reversible command unlocking a progression node using treasury Credits.</summary>
public sealed class UnlockProgressionNodeCommand : SnapshotPlanetCommand
{
    private readonly string _nodeId;

    public UnlockProgressionNodeCommand(PlanetTurnSession session, string nodeId, string nodeTitle)
        : base(session, "undo.action.unlock_node", nodeTitle)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeTitle);
        _nodeId = nodeId;
    }

    protected override bool ExecuteCore() =>
        Session.TryUnlockProgressionNode(_nodeId);
}

/// <summary>Reversible command constructing an orbital Spaceport on the active planet.</summary>
[CLSCompliant(false)]
public sealed class BuildSpaceportCommand : SnapshotPlanetCommand
{
    private readonly MultiScaleCampaignSession _campaign;
    private readonly StarSystemTurnSession _targetSystemSession;
    private readonly bool _beforeSystemSpaceport;
    private readonly ResourceYield _beforeEmpireStockpile;
    private bool _afterSystemSpaceport;
    private ResourceYield _afterEmpireStockpile;

    public BuildSpaceportCommand(MultiScaleCampaignSession campaign)
        : base(
            (campaign ?? throw new ArgumentNullException(nameof(campaign))).ActivePlanetSession,
            "undo.action.build_spaceport")
    {
        _campaign = campaign;
        _targetSystemSession = campaign.ActiveStarSystemSession;
        _beforeSystemSpaceport = _targetSystemSession.HasSpaceport;
        _beforeEmpireStockpile = campaign.EmpireStockpile.ToYield();
    }

    protected override bool ExecuteCore()
    {
        if (!_campaign.TryBuildSpaceport())
        {
            return false;
        }

        _afterSystemSpaceport = _targetSystemSession.HasSpaceport;
        _afterEmpireStockpile = _campaign.EmpireStockpile.ToYield();
        return true;
    }

    protected override void OnSnapshotRestored(bool isUndo)
    {
        _targetSystemSession.HasSpaceport = isUndo ? _beforeSystemSpaceport : _afterSystemSpaceport;
        _campaign.EmpireStockpile.SetBalances(isUndo ? _beforeEmpireStockpile : _afterEmpireStockpile);
    }
}

/// <summary>
/// Reversible command wrapping a DEBUG Figure Toolbox place/replace operation across both
/// <see cref="PlanetTurnSession"/> units/fog and client showcase figure state.
/// </summary>
public sealed class ToolboxPlanetActionCommand : SnapshotPlanetCommand
{
    private readonly Func<bool> _executeAction;
    private readonly Func<IReadOnlyList<ShowcaseFigureSaveEntry>> _captureShowcase;
    private readonly Action<IReadOnlyList<ShowcaseFigureSaveEntry>> _restoreShowcase;
    private IReadOnlyList<ShowcaseFigureSaveEntry>? _beforeShowcase;
    private IReadOnlyList<ShowcaseFigureSaveEntry>? _afterShowcase;

    public ToolboxPlanetActionCommand(
        PlanetTurnSession session,
        Func<bool> executeAction,
        Func<IReadOnlyList<ShowcaseFigureSaveEntry>> captureShowcase,
        Action<IReadOnlyList<ShowcaseFigureSaveEntry>> restoreShowcase,
        string actionKey,
        params object[] actionArgs)
        : base(session, actionKey, actionArgs)
    {
        ArgumentNullException.ThrowIfNull(executeAction);
        ArgumentNullException.ThrowIfNull(captureShowcase);
        ArgumentNullException.ThrowIfNull(restoreShowcase);

        _executeAction = executeAction;
        _captureShowcase = captureShowcase;
        _restoreShowcase = restoreShowcase;
    }

    protected override bool ExecuteCore()
    {
        IReadOnlyList<ShowcaseFigureSaveEntry> beforeShowcase = _captureShowcase();
        bool succeeded;
        try
        {
            succeeded = _executeAction();
        }
        catch
        {
            _restoreShowcase(beforeShowcase);
            throw;
        }

        if (!succeeded)
        {
            _restoreShowcase(beforeShowcase);
            return false;
        }

        _beforeShowcase = beforeShowcase;
        _afterShowcase = _captureShowcase();
        return true;
    }

    protected override void OnSnapshotRestored(bool isUndo)
    {
        IReadOnlyList<ShowcaseFigureSaveEntry>? target = isUndo ? _beforeShowcase : _afterShowcase;
        if (target is not null)
        {
            _restoreShowcase(target);
        }
    }
}
