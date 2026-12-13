using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.AI;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal enum ToolboxDropHighlightState
{
    None = 0,
    ValidEmpty = 1,
    ValidReplace = 2,
    Invalid = 3,
}

internal sealed partial class WorldMapSceneBuilder
{
    private readonly Dictionary<PlanetTurnSession, Dictionary<HexCoord, ShowcaseFigureKind>> _showcaseFiguresBySession =
        new(ReferenceEqualityComparer.Instance);

    private StandardMaterial3D? _showcaseSurfaceMaterial;
    private StandardMaterial3D? _showcaseShadowRingMaterial;
    private Shader? _showcaseAirShader;
    private ShaderMaterial? _showcaseKaanMaterial;
    private ShaderMaterial? _showcaseBayraktarMaterial;
    private ArrayMesh? _showcaseAnadoluMesh;
    private ArrayMesh? _showcaseAltayMesh;
    private ArrayMesh? _showcaseKaanMesh;
    private ArrayMesh? _showcaseBayraktarMesh;
    private ArrayMesh? _showcaseAirShadowMesh;
    private HexCoord? _lastDropPreviewCoord;
    private ToolboxDropHighlightState _lastDropPreviewState;

    public Texture2D? GetToolboxEntryTexture(FigureToolboxEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        SymbolicBadgeKind badgeKind = entry.UnitKind is { } unitKind
            ? Symbolic2DBadgeLibrary.ToUnitBadgeKind(unitKind)
            : Symbolic2DBadgeLibrary.ToShowcaseBadgeKind(entry.ShowcaseKind ?? ShowcaseFigureKind.AltayMbt);
        return _badges2D.GetTexture(badgeKind);
    }

    public bool TryResolvePlanetCoord(HexCoord coord, out HexCoord canonicalCoord) =>
        TryResolveCanonicalCoord(coord, out canonicalCoord, out _, out _);

    public bool TryGetShowcaseFigureAt(HexCoord coord, out ShowcaseFigureKind kind)
    {
        if (!TryResolveCanonicalCoord(coord, out HexCoord canonicalCoord, out _, out _))
        {
            kind = default;
            return false;
        }

        Dictionary<HexCoord, ShowcaseFigureKind> showcaseMap = EnsureShowcaseFiguresForSession(Session);
        return showcaseMap.TryGetValue(canonicalCoord, out kind);
    }

    public bool IsValidToolboxDropTarget(
        FigureToolboxEntry entry,
        HexCoord coord,
        out bool willReplaceExisting,
        out string? existingFigureLabel)
    {
        ArgumentNullException.ThrowIfNull(entry);
        willReplaceExisting = false;
        existingFigureLabel = null;

        if (!TryResolveCanonicalCoord(coord, out HexCoord canonicalCoord, out _, out _))
        {
            return false;
        }

        TerrainKind terrain = Session.GetTerrain(canonicalCoord);
        if (!entry.CanPlaceOnTerrain(terrain))
        {
            return false;
        }

        willReplaceExisting = TryDescribeOccupyingFigureAt(canonicalCoord, out existingFigureLabel);
        return true;
    }

    public IReadOnlyList<ShowcaseFigureSaveEntry> CaptureShowcaseFiguresForActiveSession()
    {
        Dictionary<HexCoord, ShowcaseFigureKind> showcaseMap = EnsureShowcaseFiguresForSession(Session);
        if (showcaseMap.Count == 0)
        {
            return [];
        }

        var entries = new List<ShowcaseFigureSaveEntry>(showcaseMap.Count);
        foreach ((HexCoord coord, ShowcaseFigureKind kind) in showcaseMap)
        {
            entries.Add(new ShowcaseFigureSaveEntry(coord.Q, coord.R, kind));
        }

        return entries;
    }

    public void RestoreShowcaseFiguresForActiveSession(IReadOnlyList<ShowcaseFigureSaveEntry>? entries)
    {
        if (entries is null)
        {
            _showcaseFiguresBySession.Remove(Session);
            return;
        }

        var restored = new Dictionary<HexCoord, ShowcaseFigureKind>(entries.Count);
        foreach (ShowcaseFigureSaveEntry entry in entries)
        {
            if (Enum.IsDefined(entry.Kind) &&
                TryResolveCanonicalCoord(new HexCoord(entry.Q, entry.R), out HexCoord canonicalCoord, out _, out _))
            {
                restored[canonicalCoord] = entry.Kind;
            }
        }

        _showcaseFiguresBySession[Session] = restored;
    }

    public bool TryDescribeOccupyingFigureAt(HexCoord coord, out string? existingFigureLabel)
    {
        existingFigureLabel = null;
        if (!TryResolveCanonicalCoord(coord, out HexCoord canonicalCoord, out _, out _))
        {
            return false;
        }

        VisibilityState vis = VisibilityState.Visible;
        if (_isFogEnabled &&
            (!TryGetVisualVisibility(Session.Fog, canonicalCoord, out vis) || vis == VisibilityState.Unexplored))
        {
            return false;
        }

        int unitCount = 0;
        PlanetaryUnitState? firstUnit = null;
        foreach (PlanetaryUnitState unit in Session.Units)
        {
            if (!unit.IsAlive || unit.Position != canonicalCoord)
            {
                continue;
            }

            bool isPlayer = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
            if (!isPlayer && _isFogEnabled && (vis != VisibilityState.Visible || unit.IsStealthed))
            {
                continue;
            }

            unitCount++;
            firstUnit ??= unit;
        }

        if (unitCount > 1)
        {
            existingFigureLabel = _localization.Format("toolbox.status.multiple_units", unitCount);
            return true;
        }

        if (firstUnit is not null)
        {
            existingFigureLabel = _localization.GetUnitName(firstUnit.Kind);
            return true;
        }

        foreach (RivalNationState rival in Session.RivalNations)
        {
            if (rival.SettlerPosition == canonicalCoord &&
                (!_isFogEnabled || vis == VisibilityState.Visible))
            {
                existingFigureLabel = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{rival.Name} ({_localization.GetUnitName(UnitKind.Settler)})");
                return true;
            }
        }

        if (TryGetShowcaseFigureAt(canonicalCoord, out ShowcaseFigureKind showcaseKind))
        {
            existingFigureLabel = _localization.Get(FigureToolboxCatalog.GetShowcaseNameKey(showcaseKind));
            return true;
        }

        return false;
    }

    public bool PlaceOrReplaceToolboxUnit(
        HexCoord coord,
        UnitKind kind,
        out PlanetaryUnitState? placedUnit,
        out IReadOnlyList<int> removedUnitIds,
        out ShowcaseFigureKind? removedShowcaseKind)
    {
        placedUnit = null;
        removedUnitIds = [];
        removedShowcaseKind = null;

        if (!TryResolveCanonicalCoord(coord, out HexCoord canonicalCoord, out _, out _) ||
            !FigureToolboxCatalog.TryGetByUnitKind(kind, out FigureToolboxEntry? entry) ||
            !entry.CanPlaceOnTerrain(Session.GetTerrain(canonicalCoord)))
        {
            return false;
        }

        if (!Session.TryPlaceOrReplaceUnit(canonicalCoord, kind, out placedUnit, out removedUnitIds))
        {
            return false;
        }

        Dictionary<HexCoord, ShowcaseFigureKind> showcaseMap = EnsureShowcaseFiguresForSession(Session);
        if (showcaseMap.TryGetValue(canonicalCoord, out ShowcaseFigureKind existingShowcase))
        {
            removedShowcaseKind = existingShowcase;
            showcaseMap.Remove(canonicalCoord);
        }

        return true;
    }

    public bool PlaceOrReplaceShowcaseFigure(
        HexCoord coord,
        ShowcaseFigureKind kind,
        out IReadOnlyList<int> removedUnitIds,
        out ShowcaseFigureKind? replacedShowcaseKind)
    {
        removedUnitIds = [];
        replacedShowcaseKind = null;

        if (!TryResolveCanonicalCoord(coord, out HexCoord canonicalCoord, out _, out _) ||
            !FigureToolboxCatalog.TryGetByShowcaseKind(kind, out FigureToolboxEntry? entry) ||
            !entry.CanPlaceOnTerrain(Session.GetTerrain(canonicalCoord)))
        {
            return false;
        }

        Dictionary<HexCoord, ShowcaseFigureKind> showcaseMap = EnsureShowcaseFiguresForSession(Session);
        if (showcaseMap.TryGetValue(canonicalCoord, out ShowcaseFigureKind existingShowcase))
        {
            replacedShowcaseKind = existingShowcase;
        }

        _ = Session.TryRemoveUnitsAt(canonicalCoord, out removedUnitIds);
        showcaseMap[canonicalCoord] = kind;
        _ = Session.RevealToolboxArea(canonicalCoord, radius: 2);
        return true;
    }

    public void UpdateToolboxDropPreview(HexCoord? hoveredCoord, ToolboxDropHighlightState state)
    {
        if (_planetToolboxDropHighlightMesh is null ||
            _toolboxDropHighlightMesh is null ||
            _toolboxDropHighlightMaterial is null)
        {
            return;
        }

        if (!hoveredCoord.HasValue ||
            state == ToolboxDropHighlightState.None ||
            !TryResolveCanonicalCoord(hoveredCoord.Value, out HexCoord canonicalCoord, out _, out _))
        {
            ClearToolboxDropPreview();
            return;
        }

        if (_planetToolboxDropHighlightMesh.Visible &&
            _lastDropPreviewCoord == canonicalCoord &&
            _lastDropPreviewState == state)
        {
            return;
        }

        _lastDropPreviewCoord = canonicalCoord;
        _lastDropPreviewState = state;

        (Color ringColor, Color emissionColor, float emissionEnergy) = state switch
        {
            ToolboxDropHighlightState.ValidEmpty => (
                new Color(0.20f, 0.90f, 0.56f, 0.94f),
                new Color(0.18f, 0.92f, 0.54f),
                1.75f),
            ToolboxDropHighlightState.ValidReplace => (
                new Color(0.98f, 0.72f, 0.18f, 0.96f),
                new Color(0.98f, 0.68f, 0.14f),
                1.90f),
            _ => (
                new Color(0.96f, 0.30f, 0.24f, 0.90f),
                new Color(0.96f, 0.26f, 0.20f),
                1.55f),
        };

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        foreach (HexCoord visualCoord in EnumerateWrappedPlanetCoords(canonicalCoord))
        {
            Vector3 center = GetFogAwarePathPoint(visualCoord, revealedOffset: 0.052f);
            bool isRevealed = !_isFogEnabled ||
                              (TryGetVisualVisibility(Session.Fog, canonicalCoord, out VisibilityState vis) &&
                               vis != VisibilityState.Unexplored);

            if (isRevealed && !_isSymbolic2DMode && _planetTerrainField is not null)
            {
                ContinuousTerrainMeshBuilder.AddConformingHexHighlightRing(
                    surface,
                    center,
                    PlanetHexRadius * 0.97f,
                    PlanetHexRadius * 0.84f,
                    ringColor,
                    _planetTerrainField.SampleSurfaceHeight,
                    yOffset: 0.052f);
            }
            else
            {
                HexMeshBuilder.AddHexHighlightRing(
                    surface,
                    center,
                    PlanetHexRadius * 0.97f,
                    PlanetHexRadius * 0.84f,
                    center.Y,
                    ringColor);
            }

            if (state == ToolboxDropHighlightState.ValidReplace)
            {
                HexMeshBuilder.AddFlatRing(
                    surface,
                    center,
                    innerRadius: 0.34f,
                    outerRadius: 0.46f,
                    center.Y + 0.008f,
                    segments: 20,
                    ringColor with { A = 0.85f });
            }
        }

        _toolboxDropHighlightMaterial.Emission = emissionColor;
        _toolboxDropHighlightMaterial.EmissionEnergyMultiplier = emissionEnergy;
        _toolboxDropHighlightMesh.ClearSurfaces();
        surface.Commit(_toolboxDropHighlightMesh);
        _planetToolboxDropHighlightMesh.Visible = true;
    }

    public void ClearToolboxDropPreview()
    {
        _lastDropPreviewCoord = null;
        _lastDropPreviewState = ToolboxDropHighlightState.None;
        if (_planetToolboxDropHighlightMesh is not null)
        {
            _planetToolboxDropHighlightMesh.Visible = false;
        }
    }

    private void RenderRuntimeShowcaseFigures(HashSet<HexCoord> occupiedCenterCoords)
    {
        Dictionary<HexCoord, ShowcaseFigureKind> showcaseMap = EnsureShowcaseFiguresForSession(Session);
        if (showcaseMap.Count == 0)
        {
            return;
        }

        EnsureShowcaseRenderResources();

        foreach ((HexCoord canonicalCoord, ShowcaseFigureKind kind) in showcaseMap)
        {
            bool isVisibleUnderFog = !_isFogEnabled ||
                                     (TryGetVisualVisibility(Session.Fog, canonicalCoord, out VisibilityState vis) &&
                                      vis != VisibilityState.Unexplored);
            if (!isVisibleUnderFog)
            {
                continue;
            }

            occupiedCenterCoords.Add(canonicalCoord);

            (string namePrefix, float yawRadians, ArrayMesh? mesh, Material? material, float hoverOffsetY, bool isAirUnit) = kind switch
            {
                ShowcaseFigureKind.TcgAnadolu => ("TcgAnadoluCarrier", 0.35f, _showcaseAnadoluMesh, (Material?)_showcaseSurfaceMaterial, 0.0f, false),
                ShowcaseFigureKind.AltayMbt => ("AltayMbt", -0.45f, _showcaseAltayMesh, (Material?)_showcaseSurfaceMaterial, 0.0f, false),
                ShowcaseFigureKind.TaiKaan => ("TaiKaanFighter", 0.62f, _showcaseKaanMesh, (Material?)_showcaseKaanMaterial, 0.58f, true),
                ShowcaseFigureKind.BayraktarUcav => ("BayraktarUcav", -0.32f, _showcaseBayraktarMesh, (Material?)_showcaseBayraktarMaterial, 0.48f, true),
                _ => ("AltayMbt", 0.0f, _showcaseAltayMesh, (Material?)_showcaseSurfaceMaterial, 0.0f, false),
            };

            if (mesh is null || material is null)
            {
                continue;
            }

            foreach (HexCoord visualCoord in EnumerateWrappedPlanetCoords(canonicalCoord))
            {
                if (_planetDynamicModels is not null)
                {
                    Vector3 topPos = GetTileTopPosition3D(visualCoord);
                    var root = new Node3D
                    {
                        Name = string.Create(CultureInfo.InvariantCulture, $"{namePrefix}_{visualCoord.Q}_{visualCoord.R}"),
                        Position = topPos,
                    };

                    root.AddChild(new MeshInstance3D
                    {
                        Name = $"{namePrefix}Body",
                        Mesh = mesh,
                        MaterialOverride = material,
                        Position = new Vector3(0.0f, hoverOffsetY, 0.0f),
                        Rotation = new Vector3(0.0f, yawRadians, 0.0f),
                        ExtraCullMargin = hoverOffsetY > 0.0f ? 0.25f : 0.0f,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
                    });

                    if (isAirUnit && _showcaseAirShadowMesh is not null && _showcaseShadowRingMaterial is not null)
                    {
                        root.AddChild(new MeshInstance3D
                        {
                            Name = $"{namePrefix}GroundRing",
                            Mesh = _showcaseAirShadowMesh,
                            MaterialOverride = _showcaseShadowRingMaterial,
                            Position = new Vector3(0.0f, 0.042f, 0.0f),
                            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                        });
                    }

                    _planetDynamicModels.AddChild(root);
                }

                if (isVisibleUnderFog)
                {
                    Vector3 badgePos = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius, 0.64f);
                    AddPlanet2DBadge(
                        Symbolic2DBadgeLibrary.ToShowcaseBadgeKind(kind),
                        string.Create(CultureInfo.InvariantCulture, $"BadgeShowcase_{kind}_{visualCoord.Q}_{visualCoord.R}"),
                        badgePos,
                        pixelSize: 0.0064f,
                        renderPriority: 9);
                }
            }
        }
    }

    private Dictionary<HexCoord, ShowcaseFigureKind> EnsureShowcaseFiguresForSession(PlanetTurnSession session)
    {
        if (_showcaseFiguresBySession.TryGetValue(session, out Dictionary<HexCoord, ShowcaseFigureKind>? existing))
        {
            return existing;
        }

        var map = new Dictionary<HexCoord, ShowcaseFigureKind>();
        if (ReferenceEquals(session, Session) &&
            TurkeyEasterEggBuilder.IsEarthWithTemplate(GetActivePlanetBodyKind(), Campaign.ActivePlanetDescriptor))
        {
            TurkeyEasterEggBuilder.TurkishVehicleCoords coords = TurkeyEasterEggBuilder.FindTurkishVehicleCoords(session, PlanetMap);
            if (coords.AnadoluCarrier is { } anadolu)
            {
                map[anadolu] = ShowcaseFigureKind.TcgAnadolu;
            }

            if (coords.AltayTank is { } altay)
            {
                map[altay] = ShowcaseFigureKind.AltayMbt;
            }

            if (coords.KaanFighter is { } kaan)
            {
                map[kaan] = ShowcaseFigureKind.TaiKaan;
            }

            if (coords.BayraktarDrone is { } bayraktar)
            {
                map[bayraktar] = ShowcaseFigureKind.BayraktarUcav;
            }
        }

        _showcaseFiguresBySession[session] = map;
        return map;
    }

    private void EnsureShowcaseRenderResources()
    {
        if (_showcaseSurfaceMaterial is not null)
        {
            return;
        }

        _showcaseSurfaceMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.62f);
        _showcaseSurfaceMaterial.Metallic = 0.18f;
        _showcaseSurfaceMaterial.MetallicSpecular = 0.26f;

        _showcaseShadowRingMaterial = HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true);
        _showcaseShadowRingMaterial.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;

        _showcaseAirShader = new Shader { Code = TurkeyEasterEggBuilder.AirVehicleHoverShaderSource };
        _showcaseKaanMaterial = TurkeyEasterEggBuilder.CreateAirHoverMaterial(_showcaseAirShader, hoverSpeed: 2.35f, hoverAmp: 0.036f, bankAmp: 0.095f, phaseOffset: 0.4f);
        _showcaseBayraktarMaterial = TurkeyEasterEggBuilder.CreateAirHoverMaterial(_showcaseAirShader, hoverSpeed: 1.85f, hoverAmp: 0.028f, bankAmp: 0.065f, phaseOffset: 2.1f);

        _showcaseAnadoluMesh = TurkeyEasterEggBuilder.BuildAnadoluCarrierMesh();
        _showcaseAltayMesh = TurkeyEasterEggBuilder.BuildAltayTankMesh();
        _showcaseKaanMesh = TurkeyEasterEggBuilder.BuildKaanFighterMesh();
        _showcaseBayraktarMesh = TurkeyEasterEggBuilder.BuildBayraktarDroneMesh();
        _showcaseAirShadowMesh = TurkeyEasterEggBuilder.BuildAirShadowMarkerMesh();
    }

    private void DisposeShowcaseRenderResources()
    {
        _showcaseFiguresBySession.Clear();
        _showcaseAnadoluMesh?.Dispose();
        _showcaseAnadoluMesh = null;
        _showcaseAltayMesh?.Dispose();
        _showcaseAltayMesh = null;
        _showcaseKaanMesh?.Dispose();
        _showcaseKaanMesh = null;
        _showcaseBayraktarMesh?.Dispose();
        _showcaseBayraktarMesh = null;
        _showcaseAirShadowMesh?.Dispose();
        _showcaseAirShadowMesh = null;
        _showcaseSurfaceMaterial?.Dispose();
        _showcaseSurfaceMaterial = null;
        _showcaseShadowRingMaterial?.Dispose();
        _showcaseShadowRingMaterial = null;
        _showcaseKaanMaterial?.Dispose();
        _showcaseKaanMaterial = null;
        _showcaseBayraktarMaterial?.Dispose();
        _showcaseBayraktarMaterial = null;
        _showcaseAirShader?.Dispose();
        _showcaseAirShader = null;
    }
}
