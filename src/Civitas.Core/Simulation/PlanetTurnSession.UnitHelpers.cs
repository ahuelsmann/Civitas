using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

public sealed partial class PlanetTurnSession
{
    internal static bool AreAdjacent(HexMapDimensions dimensions, HexCoord origin, HexCoord canonicalTarget)
    {
        if (canonicalTarget == origin)
        {
            return false;
        }

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(origin, dir, out HexCoord neighbor) &&
                neighbor == canonicalTarget)
            {
                return true;
            }
        }

        return false;
    }

    private PlanetaryUnitState CreateUnitState(
        int id,
        UnitKind kind,
        HexCoord canonicalCoord,
        string ownerCivId,
        UnitDefinition? explicitDefinition = null)
    {
        UnitSpec spec = UnitCatalog.GetSpec(kind);
        UnitDefinition? unitDef = explicitDefinition;
        if (unitDef is null)
        {
            _ = ContentCatalog.TryGetUnitVariant(kind, ownerCivId, out unitDef);
        }

        bool hasCatalogUnit = unitDef is not null;
        return new PlanetaryUnitState(
            id,
            kind,
            canonicalCoord,
            ownerCivId,
            maxMovementPoints: hasCatalogUnit ? unitDef!.MovementPoints : spec.MaxMovementPoints,
            maxActionPoints: hasCatalogUnit ? unitDef!.ActionPoints : spec.MaxActionPoints,
            visionRadius: hasCatalogUnit ? unitDef!.SightRange : spec.VisionRadius,
            maxHealth: hasCatalogUnit ? unitDef!.MaxHealth : null,
            catalogUnitId: unitDef?.Id);
    }

    private void SyncPrimarySettlerState()
    {
        if (_primarySettlerUnitId.HasValue &&
            TryGetUnit(_primarySettlerUnitId.Value, out PlanetaryUnitState? primarySettler) &&
            primarySettler.IsAlive)
        {
            Settler = new SettlerUnit(
                primarySettler.Position,
                primarySettler.MovementPoints,
                primarySettler.MaxMovementPoints,
                IsAlive: true);
            return;
        }

        if (BodyKind.SupportsTerrestrialSettler())
        {
            foreach (PlanetaryUnitState candidate in _units)
            {
                if (candidate.Kind == UnitKind.Settler &&
                    candidate.IsAlive &&
                    string.Equals(candidate.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
                {
                    _primarySettlerUnitId = candidate.Id;
                    Settler = new SettlerUnit(
                        candidate.Position,
                        candidate.MovementPoints,
                        candidate.MaxMovementPoints,
                        IsAlive: true);
                    return;
                }
            }
        }

        if (_primarySettlerUnitId.HasValue || Settler.IsAlive)
        {
            Settler = new SettlerUnit(Settler.Position, 0, Settler.MaxMovementPoints, IsAlive: false);
        }

        _primarySettlerUnitId = null;
    }

    private bool IsAdjacent(HexCoord origin, HexCoord canonicalTarget) =>
        AreAdjacent(Dimensions, origin, canonicalTarget);

    private bool TryGetPrimarySettlerUnit([NotNullWhen(true)] out PlanetaryUnitState? primarySettler)
    {
        if (_primarySettlerUnitId.HasValue &&
            TryGetUnit(_primarySettlerUnitId.Value, out PlanetaryUnitState? candidate) &&
            candidate.IsAlive)
        {
            primarySettler = candidate;
            return true;
        }

        primarySettler = null;
        return false;
    }

    private bool IsUnitAllowedOnBody(UnitDomain domain) =>
        BodyKind.SupportsTerrestrialSettler() || domain == UnitDomain.Air;

    private bool IsTerrainValidForToolboxUnit(UnitDomain domain, TerrainKind terrain, bool allowWaterTerrain) =>
        GameContentCatalog.IsTerrainPassableForUnit(ContentCatalog, domain, terrain) || (allowWaterTerrain && terrain.IsWaterTerrain());
}
