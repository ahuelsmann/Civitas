using System.Globalization;
using Civitas.Core.AI;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    public void RefreshPlanetDynamicVisuals(HexCoord? selectedCoord, bool isSettlerSelected = false, int? selectedUnitId = null)
    {
        if (_planetFog3DMistMesh is null ||
            _planetFog2DMistMesh is null ||
            _planetEntitiesMesh is null ||
            _planetHighlightsMesh is null)
        {
            return;
        }

        int wrapMarginCols = GetEffectiveWrapMarginCols();
        ulong mistSig = ComputePlanetMistSignature();
        if (_isFogEnabled)
        {
            if (!_isSymbolic2DMode && _planetMist3DSignature != mistSig)
            {
                using var mist3DSurface = new SurfaceTool();
                mist3DSurface.Begin(Mesh.PrimitiveType.Triangles);
                HexMeshBuilder.AddPlanetFbmMistSurface(
                    mist3DSurface,
                    PlanetDimensions,
                    PlanetHexRadius,
                    wrapMarginCols,
                    PlanetPolarApronRows,
                    isFlat2D: false,
                    (col, row) => GetVisualVisibility(Session.Fog, col, row),
                    (col, row) => _planetTerrainField is not null
                        ? _planetTerrainField.SampleTilePeakHeight(col, row)
                        : GetTerrainStyle(Session.GetTerrain(col, row)).Height,
                    _planetTerrainField is not null ? _planetTerrainField.SampleSurfaceHeight : null);
                _planetFog3DMistMesh.Mesh = mist3DSurface.Commit();
                _planetMist3DSignature = mistSig;
            }
            else if (_isSymbolic2DMode && _planetMist2DSignature != mistSig)
            {
                using var mist2DSurface = new SurfaceTool();
                mist2DSurface.Begin(Mesh.PrimitiveType.Triangles);
                HexMeshBuilder.AddPlanetFbmMistSurface(
                    mist2DSurface,
                    PlanetDimensions,
                    PlanetHexRadius,
                    wrapMarginCols,
                    PlanetPolarApronRows,
                    isFlat2D: true,
                    (col, row) => GetVisualVisibility(Session.Fog, col, row),
                    (col, row) => GetTerrainStyle(Session.GetTerrain(col, row)).Height);
                _planetFog2DMistMesh.Mesh = mist2DSurface.Commit();
                _planetMist2DSignature = mistSig;
            }
        }

        _planetFog3DMistMesh.Visible = _isFogEnabled && !_isSymbolic2DMode;
        _planetFog2DMistMesh.Visible = _isFogEnabled && _isSymbolic2DMode;

        ClearNodeChildren(_planetDynamicModels);
        ClearNodeChildren(_planet2DDynamicBadges);

        using var entityShaded = new SurfaceTool();
        entityShaded.Begin(Mesh.PrimitiveType.Triangles);

        using var entityEmissive = new SurfaceTool();
        entityEmissive.Begin(Mesh.PrimitiveType.Triangles);

        using var resourceEmissive = new SurfaceTool();
        resourceEmissive.Begin(Mesh.PrimitiveType.Triangles);

        using var selectionSurface = new SurfaceTool();
        selectionSurface.Begin(Mesh.PrimitiveType.Triangles);

        var occupiedCenterCoords = new HashSet<HexCoord>();

        AddRoadCorridor(entityShaded);
        RenderConstructedPlanetRoads(entityShaded);

        var unitCountAtCoord = new Dictionary<HexCoord, int>();
        foreach (PlanetaryUnitState unit in Session.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            bool isPlayerUnit = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
            if (!isPlayerUnit &&
                _isFogEnabled &&
                (!Session.Fog.TryGetVisibility(unit.Position, out VisibilityState unitVis) ||
                 unitVis != VisibilityState.Visible ||
                 unit.IsStealthed))
            {
                continue;
            }

            unitCountAtCoord[unit.Position] = unitCountAtCoord.GetValueOrDefault(unit.Position) + 1;
        }

        var unitStackCursor = new Dictionary<HexCoord, int>();
        PlanetaryUnitState? activeSelectedUnit = null;

        foreach (PlanetaryUnitState unit in Session.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            bool isPlayerUnit = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
            if (!isPlayerUnit &&
                _isFogEnabled &&
                (!Session.Fog.TryGetVisibility(unit.Position, out VisibilityState unitVis) ||
                 unitVis != VisibilityState.Visible ||
                 unit.IsStealthed))
            {
                continue;
            }

            int totalAtCoord = unitCountAtCoord.GetValueOrDefault(unit.Position, 1);
            int stackIdx = unitStackCursor.GetValueOrDefault(unit.Position);
            unitStackCursor[unit.Position] = stackIdx + 1;

            Vector3 stackOffset = Vector3.Zero;
            if (totalAtCoord > 1)
            {
                float angle = 0.40f + (stackIdx * (MathF.Tau / totalAtCoord));
                stackOffset = new Vector3(MathF.Cos(angle) * 0.34f, 0.0f, MathF.Sin(angle) * 0.34f);
            }

            occupiedCenterCoords.Add(unit.Position);

            _ = GameContentCatalog.TryResolveUnit(Session.ContentCatalog, unit, out UnitDefinition? unitDef);
            foreach (HexCoord visualPos in EnumerateWrappedPlanetCoords(unit.Position))
            {
                Vector3 basePos = GetTileTopPosition3D(visualPos);
                Vector3 unit3DPos = basePos + stackOffset;
                if (_planetTerrainField is not null && stackOffset.LengthSquared() > 1e-6f)
                {
                    unit3DPos = new Vector3(
                        unit3DPos.X,
                        _planetTerrainField.SampleSurfaceHeight(unit3DPos.X, unit3DPos.Z),
                        unit3DPos.Z);
                }

                SymbolicBadgeKind unitBadgeKind = Symbolic2DBadgeLibrary.ToUnitBadgeKind(unit.Kind);
                if (TryAddCatalogVariantModel3D(unitDef, unit, visualPos, unit3DPos, out SymbolicBadgeKind? variantBadge))
                {
                    unitBadgeKind = variantBadge ?? unitBadgeKind;
                }
                else
                {
                    unitBadgeKind = variantBadge ?? unitBadgeKind;
                    if (isPlayerUnit && unit.Kind == UnitKind.Settler)
                    {
                        if (!TryAddDynamicModel(CivitasModelKind.SettlerWagon, $"SettlerWagon_{unit.Id}_{visualPos.Q}_{visualPos.R}", unit3DPos, yawRadians: -0.22f))
                        {
                            HexMeshBuilder.AddSettlerWagon(entityShaded, entityEmissive, unit3DPos);
                        }
                    }
                    else
                    {
                        AddSpecializedUnitMarker3D(entityShaded, entityEmissive, unit, unit3DPos, isPlayerUnit);
                    }
                }

                if (unit.IsFortified)
                {
                    HexMeshBuilder.AddFlatRing(
                        entityEmissive,
                        new Vector3(unit3DPos.X, unit3DPos.Y + 0.022f, unit3DPos.Z),
                        0.28f,
                        0.36f,
                        unit3DPos.Y + 0.022f,
                        6,
                        new Color(0.96f, 0.78f, 0.30f, 0.85f));
                }

                if (unit.IsStealthed)
                {
                    HexMeshBuilder.AddFlatRing(
                        entityEmissive,
                        new Vector3(unit3DPos.X, unit3DPos.Y + 0.024f, unit3DPos.Z),
                        0.22f,
                        0.30f,
                        unit3DPos.Y + 0.024f,
                        16,
                        new Color(0.68f, 0.44f, 0.98f, 0.78f));
                }

                Vector3 badgePos = HexGridLayout.GetHexCenter(visualPos, PlanetHexRadius, 0.64f) + stackOffset;
                float badgeSize = totalAtCoord > 1 ? 0.0048f : 0.0064f;
                Color? rivalColor = !isPlayerUnit ? new Color(0.96f, 0.34f, 0.28f) : null;
                AddPlanet2DBadge(
                    unitBadgeKind,
                    $"BadgeUnit_{unit.Id}_{visualPos.Q}_{visualPos.R}",
                    badgePos,
                    pixelSize: badgeSize,
                    renderPriority: 9,
                    factionColor: rivalColor,
                    isStealthed: unit.IsStealthed);
                AddCatalogEmblemTagIfCustom(unitDef, unit, visualPos, badgePos);
            }

            if (isPlayerUnit &&
                ((selectedUnitId.HasValue && unit.Id == selectedUnitId.Value) ||
                 (!selectedUnitId.HasValue && isSettlerSelected && unit.Kind == UnitKind.Settler && unit.Position == Session.Settler.Position)))
            {
                activeSelectedUnit = unit;
            }
        }

        if (activeSelectedUnit is not null && activeSelectedUnit.MovementPoints > 0)
        {
            var validMoveColor = new Color(0.26f, 0.74f, 0.82f, 0.52f);
            foreach (HexCoord moveTarget in Session.GetValidMoveTargets(activeSelectedUnit.Id))
            {
                foreach (HexCoord visualTarget in EnumerateWrappedPlanetCoords(moveTarget))
                {
                    Vector3 targetPos = GetActiveTileTopPosition(visualTarget);
                    if (!_isSymbolic2DMode && _planetTerrainField is not null)
                    {
                        ContinuousTerrainMeshBuilder.AddConformingHexHighlightRing(
                            entityEmissive,
                            targetPos,
                            PlanetHexRadius * 0.90f,
                            PlanetHexRadius * 0.83f,
                            validMoveColor,
                            _planetTerrainField.SampleSurfaceHeight,
                            yOffset: 0.024f);
                    }
                    else
                    {
                        HexMeshBuilder.AddHexHighlightRing(
                            entityEmissive,
                            targetPos,
                            PlanetHexRadius * 0.90f,
                            PlanetHexRadius * 0.83f,
                            targetPos.Y + 0.022f,
                            validMoveColor);
                    }
                }
            }
        }

        foreach ((int tileIndex, SettlementStage stage) in Session.Settlements)
        {
            int col = tileIndex % PlanetDimensions.Width;
            int row = tileIndex / PlanetDimensions.Width;
            HexCoord canonCoord = HexCoord.FromOffset(col, row);
            occupiedCenterCoords.Add(canonCoord);

            foreach (HexCoord visualCoord in EnumerateWrappedPlanetCoords(canonCoord))
            {
                Vector3 siteTop = GetTileTopPosition3D(visualCoord);
                Vector3 badgePos = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius, 0.64f);

                if (stage == SettlementStage.PioneerCamp)
                {
                    string nodeName = string.Create(CultureInfo.InvariantCulture, $"PioneerCamp_{visualCoord.Q}_{visualCoord.R}");
                    if (!TryAddDynamicModel(CivitasModelKind.PioneerCamp, nodeName, siteTop))
                    {
                        HexMeshBuilder.AddPioneerCamp(entityShaded, entityEmissive, siteTop);
                    }

                    AddPlanet2DBadge(SymbolicBadgeKind.PioneerCamp, $"BadgeCamp_{visualCoord.Q}_{visualCoord.R}", badgePos, pixelSize: 0.0066f, renderPriority: 8);
                }
                else if (stage == SettlementStage.City)
                {
                    string nodeName = string.Create(CultureInfo.InvariantCulture, $"AncientCity_{visualCoord.Q}_{visualCoord.R}");
                    if (!TryAddDynamicModel(CivitasModelKind.AncientCity, nodeName, siteTop))
                    {
                        HexMeshBuilder.AddCity(entityShaded, entityEmissive, siteTop);
                    }

                    AddPlanet2DBadge(SymbolicBadgeKind.AncientCity, $"BadgeCity_{visualCoord.Q}_{visualCoord.R}", badgePos, pixelSize: 0.0070f, renderPriority: 8);
                }
            }
        }

        IReadOnlyList<SpecializedSiteState> visibleSites = _isFogEnabled
            ? Session.Sites.GetSitesVisibleTo(
                PlanetTurnSession.PlayerCivilizationId,
                Session.Fog,
                Session.HasPlayerCounterIntelligence)
            : Session.Sites.AllSites;
        foreach (SpecializedSiteState site in visibleSites)
        {
            occupiedCenterCoords.Add(site.Position);
            SymbolicBadgeKind badgeKind = Symbolic2DBadgeLibrary.ToSpecializedSiteBadgeKind(site.Kind);
            float badgeSize = site.Kind == SpecializedSiteKind.LargeCity ? 0.0072f : 0.0066f;

            foreach (HexCoord visualCoord in EnumerateWrappedPlanetCoords(site.Position))
            {
                Vector3 siteTop = GetTileTopPosition3D(visualCoord);
                Vector3 badgePos = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius, 0.64f);
                HexMeshBuilder.AddSpecializedSite(entityShaded, entityEmissive, siteTop, site.Kind);
                AddPlanet2DBadge(
                    badgeKind,
                    string.Create(CultureInfo.InvariantCulture, $"BadgeSite_{site.Id}_{visualCoord.Q}_{visualCoord.R}"),
                    badgePos,
                    pixelSize: badgeSize,
                    renderPriority: 8);
            }
        }

        RenderRevealedRivalEntities(entityShaded, entityEmissive, occupiedCenterCoords);
        RenderRuntimeShowcaseFigures(occupiedCenterCoords);

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -wrapMarginCols; col < PlanetDimensions.Width + wrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapsEastWest ? PlanetDimensions.WrapOffsetColumn(col) : col;
                if (GetVisualVisibility(Session.Fog, canonicalCol, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);

                TileBorderState borderState = PlanetBorderGrid.GetTile(canonicalCol, row);
                if (borderState.IsCrossing)
                {
                    occupiedCenterCoords.Add(canonicalCoord);
                    AddPlanet2DBadge(
                        SymbolicBadgeKind.BorderCrossing,
                        string.Create(CultureInfo.InvariantCulture, $"BadgeCrossing_{col}_{row}"),
                        new Vector3(center.X, 0.64f, center.Z),
                        pixelSize: 0.0064f,
                        renderPriority: 8);
                }

                TileImprovementKind improvement = Session.GetTileImprovement(canonicalCol, row);
                TileResourceDeposit? deposit = Session.GetResourceDeposit(canonicalCol, row);
                TerrainKind terrain = Session.GetTerrain(canonicalCol, row);
                bool hasCenterOccupant = occupiedCenterCoords.Contains(canonicalCoord);
                bool hasTerrainIcon = Symbolic2DBadgeLibrary.ToTerrainDecalBadgeKind(terrain).HasValue;

                if (improvement != TileImprovementKind.None)
                {
                    int impSeed = (canonicalCol * 73856093) ^ (row * 19349663) ^ ((int)improvement * 49979687);
                    Vector3 tileTop3D = GetTileTopPosition3D(visualCoord);
                    BiomePropMeshBuilder.AddTileImprovementProps(
                        entityShaded,
                        resourceEmissive,
                        improvement,
                        deposit?.Flavor,
                        tileTop3D,
                        impSeed,
                        offsetFromCenter: hasCenterOccupant || borderState.IsBorderTile || terrain is TerrainKind.Forest or TerrainKind.Jungle or TerrainKind.Oasis);

                    if (Symbolic2DBadgeLibrary.ToImprovementBadgeKind(improvement) is { } impBadgeKind)
                    {
                        Vector3 impBadgeOffset = hasCenterOccupant
                            ? new Vector3(-0.48f, 0.56f, 0.40f)
                            : new Vector3(0.0f, 0.56f, 0.0f);
                        float impBadgeSize = hasCenterOccupant ? 0.0036f : 0.0054f;
                        AddPlanet2DBadge(
                            impBadgeKind,
                            string.Create(CultureInfo.InvariantCulture, $"BadgeImp_{col}_{row}"),
                            new Vector3(center.X, 0.0f, center.Z) + impBadgeOffset,
                            pixelSize: impBadgeSize,
                            renderPriority: hasCenterOccupant ? 10 : 7);
                    }
                }

                if (deposit is { } activeDeposit)
                {
                    bool skipRawDepositProp =
                        (improvement == TileImprovementKind.OilWell && activeDeposit.Flavor == ResourceDepositFlavor.Oil) ||
                        (improvement == TileImprovementKind.Plantation && activeDeposit.Flavor == ResourceDepositFlavor.Grapes);

                    if (!skipRawDepositProp)
                    {
                        int depositSeed = (canonicalCol * 73856093) ^ (row * 19349663) ^ ((int)activeDeposit.Flavor * 83492791);
                        Vector3 tileTop3D = GetTileTopPosition3D(visualCoord);
                        BiomePropMeshBuilder.AddResourceDepositProps(
                            entityShaded,
                            resourceEmissive,
                            activeDeposit,
                            tileTop3D,
                            depositSeed,
                            offsetFromCenter: hasCenterOccupant || improvement != TileImprovementKind.None || borderState.IsBorderTile || terrain is TerrainKind.Mountain or TerrainKind.Volcano or TerrainKind.Glacier or TerrainKind.Oasis or TerrainKind.Forest or TerrainKind.Jungle);
                    }

                    Vector3 offset = hasCenterOccupant || improvement != TileImprovementKind.None
                        ? new Vector3(0.54f, 0.50f, 0.44f)
                        : hasTerrainIcon
                            ? new Vector3(0.42f, 0.50f, 0.34f)
                            : new Vector3(0.0f, 0.50f, 0.0f);
                    float size = hasCenterOccupant || improvement != TileImprovementKind.None ? 0.0028f : 0.0036f;

                    AddPlanet2DBadge(
                        Symbolic2DBadgeLibrary.ToDepositBadgeKind(activeDeposit),
                        string.Create(CultureInfo.InvariantCulture, $"BadgeRes_{col}_{row}"),
                        new Vector3(center.X, 0.0f, center.Z) + offset,
                        pixelSize: size,
                        renderPriority: hasCenterOccupant || improvement != TileImprovementKind.None ? 10 : 6);
                }
            }
        }

        if (activeSelectedUnit is not null)
        {
            foreach (HexCoord visualSel in EnumerateWrappedPlanetCoords(activeSelectedUnit.Position))
            {
                Vector3 selPos = GetActiveTileTopPosition(visualSel);
                var brightUnitRing = new Color(0.32f, 0.84f, 0.82f, 0.95f);
                var innerUnitRing = new Color(0.56f, 0.88f, 0.88f, 0.90f);
                if (!_isSymbolic2DMode && _planetTerrainField is not null)
                {
                    ContinuousTerrainMeshBuilder.AddConformingHexHighlightRing(
                        selectionSurface,
                        selPos,
                        PlanetHexRadius * 0.98f,
                        PlanetHexRadius * 0.87f,
                        brightUnitRing,
                        _planetTerrainField.SampleSurfaceHeight,
                        yOffset: 0.036f);
                }
                else
                {
                    HexMeshBuilder.AddHexHighlightRing(
                        selectionSurface,
                        selPos,
                        PlanetHexRadius * 0.98f,
                        PlanetHexRadius * 0.87f,
                        selPos.Y + 0.036f,
                        brightUnitRing);
                }

                HexMeshBuilder.AddFlatRing(
                    selectionSurface,
                    selPos,
                    innerRadius: 0.45f,
                    outerRadius: 0.56f,
                    selPos.Y + 0.034f,
                    segments: 24,
                    innerUnitRing);
            }
        }
        else if (selectedCoord.HasValue)
        {
            (int sCol, int sRow) = selectedCoord.Value.ToOffset();
            if (PlanetDimensions.IsOffsetInBounds(sCol, sRow))
            {
                foreach (HexCoord visualSel in EnumerateWrappedPlanetCoords(selectedCoord.Value))
                {
                    Vector3 selPos = GetActiveTileTopPosition(visualSel);
                    var selColor = new Color(0.56f, 0.84f, 0.88f, 0.68f);
                    if (!_isSymbolic2DMode && _planetTerrainField is not null)
                    {
                        ContinuousTerrainMeshBuilder.AddConformingHexHighlightRing(
                            selectionSurface,
                            selPos,
                            PlanetHexRadius * 0.96f,
                            PlanetHexRadius * 0.89f,
                            selColor,
                            _planetTerrainField.SampleSurfaceHeight,
                            yOffset: 0.030f);
                    }
                    else
                    {
                        HexMeshBuilder.AddHexHighlightRing(
                            selectionSurface,
                            selPos,
                            PlanetHexRadius * 0.96f,
                            PlanetHexRadius * 0.89f,
                            selPos.Y + 0.030f,
                            selColor);
                    }
                }
            }
        }

        _planetEntitiesMesh.Mesh = entityShaded.Commit();
        _planetHighlightsMesh.Mesh = entityEmissive.Commit();
        if (_planetResourceEmissiveMesh is not null)
        {
            _planetResourceEmissiveMesh.Mesh = resourceEmissive.Commit();
        }
        if (_selectionRingMesh is not null)
        {
            _selectionRingMesh.ClearSurfaces();
            selectionSurface.Commit(_selectionRingMesh);
        }

        _dayNightWeather.RefreshPlanetAtmosphere(
            Session,
            EnumerateWrappedPlanetCoords,
            GetTileTopPosition3D,
            coord =>
            {
                (int col, int row) = coord.ToOffset();
                return PlanetDimensions.IsOffsetInBounds(col, row)
                    ? GetVisualVisibility(Session.Fog, col, row)
                    : VisibilityState.Unexplored;
            },
            CrossingCoord,
            _isSymbolic2DMode,
            fogSignature: mistSig);

        if (_planetRiversSignature != mistSig)
        {
            RefreshPlanetRivers();
            _planetRiversSignature = mistSig;
        }

        if (_planetWildlifeRoot is not null)
        {
            _wildlifeController.PopulatePlanetWildlife(
                _planetWildlifeRoot,
                Session,
                PlanetMap,
                _planetTerrainField,
                PlanetBorderGrid,
                GetActivePlanetBodyKind(),
                wrapMarginCols,
                (col, row) => GetVisualVisibility(Session.Fog, col, row),
                terrain => GetTerrainStyle(terrain).Height,
                occupiedCenterCoords,
                _isSymbolic2DMode);
        }
    }

    private void RenderRevealedRivalEntities(
        SurfaceTool entityShaded,
        SurfaceTool entityEmissive,
        HashSet<HexCoord> occupiedCenterCoords)
    {
        foreach (RivalNationState rival in Session.RivalNations)
        {
            Color factionColor = Color.FromHtml(rival.PrimaryColorHex);
            string safeTag = rival.CivilizationId.Replace('-', '_');

            if (rival.SettlerPosition is { } settlerCoord &&
                TryGetVisualVisibility(Session.Fog, settlerCoord, out VisibilityState unitVis) &&
                unitVis == VisibilityState.Visible)
            {
                occupiedCenterCoords.Add(settlerCoord);
                foreach (HexCoord visualPos in EnumerateWrappedPlanetCoords(settlerCoord))
                {
                    Vector3 pos3D = GetTileTopPosition3D(visualPos);
                    if (!TryAddDynamicModel(CivitasModelKind.SettlerWagon, $"RivalSettler_{safeTag}_{visualPos.Q}_{visualPos.R}", pos3D, yawRadians: 0.35f))
                    {
                        HexMeshBuilder.AddSettlerWagon(entityShaded, entityEmissive, pos3D);
                    }

                    Vector3 ringPos = GetActiveTileTopPosition(visualPos);
                    HexMeshBuilder.AddHexHighlightRing(
                        entityEmissive,
                        ringPos,
                        PlanetHexRadius * 0.90f,
                        PlanetHexRadius * 0.78f,
                        ringPos.Y + 0.024f,
                        factionColor);

                    Vector3 badgePos = HexGridLayout.GetHexCenter(visualPos, PlanetHexRadius, 0.64f);
                    AddPlanet2DBadge(SymbolicBadgeKind.SettlerWagon, $"BadgeRivalSettler_{safeTag}_{visualPos.Q}_{visualPos.R}", badgePos, pixelSize: 0.0062f, renderPriority: 9, factionColor: factionColor);
                }
            }

            RenderRivalSiteGroup(
                rival.CampPositions,
                CivitasModelKind.PioneerCamp,
                SymbolicBadgeKind.PioneerCamp,
                $"RivalCamp_{safeTag}",
                $"BadgeRivalCamp_{safeTag}",
                badgePixelSize: 0.0064f,
                factionColor,
                entityShaded,
                entityEmissive,
                occupiedCenterCoords,
                isCity: false);

            RenderRivalSiteGroup(
                rival.CityPositions,
                CivitasModelKind.AncientCity,
                SymbolicBadgeKind.AncientCity,
                $"RivalCity_{safeTag}",
                $"BadgeRivalCity_{safeTag}",
                badgePixelSize: 0.0068f,
                factionColor,
                entityShaded,
                entityEmissive,
                occupiedCenterCoords,
                isCity: true);

            foreach (HexCoord borderCoord in rival.OwnedBorderCoords)
            {
                if (!TryGetVisualVisibility(Session.Fog, borderCoord, out VisibilityState vis) || vis == VisibilityState.Unexplored)
                {
                    continue;
                }

                TileBorderState borderState = PlanetBorderGrid.GetTile(borderCoord);
                if (!borderState.IsBorderTile)
                {
                    continue;
                }

                HexEdgeMask connections = PlanetBorderGrid.GetConnectionMask(borderCoord);
                foreach (HexCoord visualPos in EnumerateWrappedPlanetCoords(borderCoord))
                {
                    Vector3 center = HexGridLayout.GetHexCenter(visualPos, PlanetHexRadius);
                    float y = GetActiveTileTopPosition(visualPos).Y + 0.028f;
                    HexMeshBuilder.AddHexCap(entityEmissive, new Vector3(center.X, y, center.Z), 0.09f, y, y + 0.025f, factionColor, factionColor);
                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (!connections.HasEdge(dir))
                        {
                            continue;
                        }

                        Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
                        HexMeshBuilder.AddRibbonSegment(
                            entityEmissive,
                            new Vector3(center.X, y, center.Z),
                            new Vector3(edgeMid.X, y, edgeMid.Z),
                            0.06f,
                            0.024f,
                            factionColor,
                            factionColor);
                    }
                }
            }
        }
    }

    private void RenderRivalSiteGroup(
        IReadOnlyList<HexCoord> coords,
        CivitasModelKind modelKind,
        SymbolicBadgeKind badgeKind,
        string modelPrefix,
        string badgePrefix,
        float badgePixelSize,
        Color factionColor,
        SurfaceTool entityShaded,
        SurfaceTool entityEmissive,
        HashSet<HexCoord> occupiedCenterCoords,
        bool isCity)
    {
        float outerRadius = PlanetHexRadius * (isCity ? 0.92f : 0.90f);
        float innerRadius = PlanetHexRadius * (isCity ? 0.80f : 0.78f);

        foreach (HexCoord siteCoord in coords)
        {
            if (!TryGetVisualVisibility(Session.Fog, siteCoord, out VisibilityState vis) || vis == VisibilityState.Unexplored)
            {
                continue;
            }

            occupiedCenterCoords.Add(siteCoord);
            foreach (HexCoord visualPos in EnumerateWrappedPlanetCoords(siteCoord))
            {
                Vector3 siteTop = GetTileTopPosition3D(visualPos);
                if (!TryAddDynamicModel(modelKind, $"{modelPrefix}_{visualPos.Q}_{visualPos.R}", siteTop))
                {
                    if (isCity)
                    {
                        HexMeshBuilder.AddCity(entityShaded, entityEmissive, siteTop);
                    }
                    else
                    {
                        HexMeshBuilder.AddPioneerCamp(entityShaded, entityEmissive, siteTop);
                    }
                }

                Vector3 ringPos = GetActiveTileTopPosition(visualPos);
                HexMeshBuilder.AddHexHighlightRing(
                    entityEmissive,
                    ringPos,
                    outerRadius,
                    innerRadius,
                    ringPos.Y + 0.024f,
                    factionColor);

                Vector3 badgePos = HexGridLayout.GetHexCenter(visualPos, PlanetHexRadius, 0.64f);
                AddPlanet2DBadge(badgeKind, $"{badgePrefix}_{visualPos.Q}_{visualPos.R}", badgePos, pixelSize: badgePixelSize, renderPriority: 8, factionColor: factionColor);
            }
        }
    }
}
