using Civitas.Core.AI;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    private void RenderRevealedRivalEntities(
        SurfaceTool entityShaded,
        SurfaceTool entityEmissive,
        HashSet<HexCoord> occupiedCenterCoords)
    {
        if (!Session.BodyKind.SupportsTerrestrialSettler())
        {
            return;
        }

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
                    if (!TryAddAnimatedUnitModel(
                        CivitasModelKind.SettlerWagon,
                        $"RivalSettler_{safeTag}_{visualPos.Q}_{visualPos.R}",
                        pos3D,
                        UnitIdleMotionKind.WagonIdle,
                        ComputeUnitPhaseOffset(safeTag.GetHashCode(StringComparison.Ordinal), settlerCoord),
                        shadowRadius: 0.38f,
                        yawRadians: 0.35f,
                        isRivalFaction: true))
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
                if (!TryAddDynamicModel(modelKind, $"{modelPrefix}_{visualPos.Q}_{visualPos.R}", siteTop, isRivalFaction: true))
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
