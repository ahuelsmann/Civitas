using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;

namespace Civitas.Application.Services;

/// <summary>
/// Default <see cref="ICampaignGeneratorService"/> executing deterministic world generation off-thread via <see cref="Task"/>.
/// </summary>
[CLSCompliant(false)]
public sealed class AsyncCampaignGeneratorService : ICampaignGeneratorService
{
    private static readonly HexMapDimensions DefaultPlanetDimensions = new(160, 128, wrapsEastWest: true);
    private static readonly HexMapDimensions DefaultStarSystemDimensions = new(28, 28, wrapsEastWest: false);
    private static readonly HexMapDimensions DefaultGalaxyDimensions = new(32, 24, wrapsEastWest: false);
    private readonly IGameContentCatalog? _defaultContentCatalog;

    /// <summary>
    /// Initializes a new <see cref="AsyncCampaignGeneratorService"/> with an optional default <see cref="IGameContentCatalog"/>.
    /// </summary>
    public AsyncCampaignGeneratorService(IGameContentCatalog? defaultContentCatalog = null)
    {
        _defaultContentCatalog = defaultContentCatalog;
    }

    /// <inheritdoc />
    public Task<MultiScaleCampaignSession> GenerateCampaignAsync(
        CampaignGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        CampaignGenerationRequest effectiveRequest = request.ContentCatalog is null && _defaultContentCatalog is not null
            ? request with { ContentCatalog = _defaultContentCatalog }
            : request;

        return Task.Run(() => GenerateSynchronously(effectiveRequest, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Synchronously generates a <see cref="MultiScaleCampaignSession"/> from <paramref name="request"/>.
    /// </summary>
    public static MultiScaleCampaignSession GenerateSynchronously(
        CampaignGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        ResourceStockpile initialStockpile = request.InitialStockpile?.Clone()
            ?? new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40);

        IGameContentCatalog effectiveCatalog = request.ContentCatalog ?? GameContentCatalog.Default;
        HexMapDimensions planetDimensions = request.PlanetDimensions
            ?? GameContentCatalog.ResolveEarthPlanetDimensions(effectiveCatalog, DefaultPlanetDimensions);

        var session = new MultiScaleCampaignSession(
            request.Seed,
            planetDimensions,
            request.StarSystemDimensions ?? DefaultStarSystemDimensions,
            request.GalaxyDimensions ?? DefaultGalaxyDimensions,
            initialStockpile,
            request.RivalCount,
            request.ContentCatalog,
            request.OuterPlanetDimensions);

        cancellationToken.ThrowIfCancellationRequested();

        if (request.RevealStartingSlice)
        {
            int settlerVisionRadius = PlanetTurnSession.SettlerVisionRadius;
            foreach (PlanetaryUnitState unit in session.HomePlanetSession.Units)
            {
                if (unit.IsAlive &&
                    unit.Kind == UnitKind.Settler &&
                    string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
                {
                    settlerVisionRadius = unit.VisionRadius;
                    break;
                }
            }

            session.HomePlanetSession.Fog.RevealRadius(session.HomePlanetMap.StartingSettlerCoord, 4);
            session.HomePlanetSession.Fog.DimVisibleToExplored();
            session.HomePlanetSession.Fog.RevealRadius(
                session.HomePlanetMap.StartingSettlerCoord,
                settlerVisionRadius);
        }

        return session;
    }
}
