using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Space;

public sealed partial class MultiScaleCampaignSession
{
    /// <summary>
    /// Restores the synchronized turn counter across the campaign and active sessions.
    /// </summary>
    public void RestoreTurnNumber(int turnNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);

        TurnNumber = turnNumber;
        GalaxySession.RestoreTurnNumber(turnNumber);
        ActiveStarSystemSession.RestoreTurnNumber(turnNumber);
        if (!ReferenceEquals(ActiveStarSystemSession, HomeStarSystemSession))
        {
            HomeStarSystemSession.RestoreTurnNumber(turnNumber);
        }
    }

    /// <summary>
    /// Restores the active star system and planetary theater to <paramref name="starSystemCoord"/> and
    /// <paramref name="planetCoord"/>, materializing and optionally marking the planet as colonized.
    /// </summary>
    public bool TryRestoreActiveLocation(
        HexCoord starSystemCoord,
        HexCoord planetCoord,
        bool markColonized = false)
    {
        if (!GalaxySession.Map.Dimensions.TryResolveAxialIndex(starSystemCoord, out _, out HexCoord canonicalSystem))
        {
            return false;
        }

        if (canonicalSystem == GalaxySession.Map.HomeSystemCoord)
        {
            ActiveStarSystemCoord = canonicalSystem;
            ActiveStarSystemSession = HomeStarSystemSession;
        }
        else
        {
            if (GalaxySession.Fog.GetVisibility(canonicalSystem) == VisibilityState.Unexplored)
            {
                GalaxySession.Fog.RevealRadius(canonicalSystem, 0);
            }

            if (!TrySelectStarSystem(canonicalSystem))
            {
                return false;
            }
        }

        if (!ActiveStarSystemSession.Map.Dimensions.TryResolveAxialIndex(planetCoord, out _, out HexCoord canonicalPlanet))
        {
            return false;
        }

        if (canonicalSystem == GalaxySession.Map.HomeSystemCoord &&
            canonicalPlanet == HomeStarSystemSession.Map.EarthCoord)
        {
            SwitchToHomePlanet();
            return true;
        }

        if (canonicalSystem != GalaxySession.Map.HomeSystemCoord &&
            canonicalPlanet == HomeStarSystemSession.Map.EarthCoord &&
            !markColonized &&
            ActiveStarSystemSession.Map.GetObject(canonicalPlanet) is not (SpaceObjectKind.Planet or SpaceObjectKind.Earth or SpaceObjectKind.Moon))
        {
            return true;
        }

        if (ActiveStarSystemSession.Fog.GetVisibility(canonicalPlanet) == VisibilityState.Unexplored)
        {
            ActiveStarSystemSession.Fog.RevealRadius(canonicalPlanet, 0);
        }

        if (!TrySelectPlanet(canonicalPlanet))
        {
            return false;
        }

        if (markColonized)
        {
            _ = ActiveStarSystemSession.TryMarkPlanetColonized(canonicalPlanet);
        }

        return true;
    }
}
