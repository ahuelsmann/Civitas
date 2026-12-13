using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;

namespace Civitas.Application.Services;

/// <summary>
/// Default <see cref="ICampaignGeneratorService"/> executing deterministic world generation off-thread via <see cref="Task"/>.
/// </summary>
[CLSCompliant(false)]
public sealed class AsyncCampaignGeneratorService : ICampaignGeneratorService
{
    private static readonly HexMapDimensions LegacyV1DefaultPlanetDimensions = new(40, 28, wrapsEastWest: true);
    private static readonly HexMapDimensions LegacyV2V3DefaultPlanetDimensions = new(96, 48, wrapsEastWest: true);
    private static readonly HexMapDimensions DefaultPlanetDimensions = new(160, 128, wrapsEastWest: true);
    private static readonly HexMapDimensions LegacyDefaultStarSystemDimensions = new(24, 24, wrapsEastWest: false);
    private static readonly HexMapDimensions DefaultStarSystemDimensions = new(28, 28, wrapsEastWest: false);
    private static readonly HexMapDimensions DefaultGalaxyDimensions = new(32, 24, wrapsEastWest: false);

    /// <inheritdoc />
    public Task<MultiScaleCampaignSession> GenerateCampaignAsync(
        CampaignGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (request.GenerationVersion == WorldGenerationVersion.None || !Enum.IsDefined(request.GenerationVersion))
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                request.GenerationVersion,
                "CampaignGenerationRequest.GenerationVersion must be a defined non-None enum value.");
        }

        return Task.Run(() => GenerateSynchronously(request, cancellationToken), cancellationToken);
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
        if (request.GenerationVersion == WorldGenerationVersion.None || !Enum.IsDefined(request.GenerationVersion))
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                request.GenerationVersion,
                "CampaignGenerationRequest.GenerationVersion must be a defined non-None enum value.");
        }

        ResourceStockpile initialStockpile = request.InitialStockpile?.Clone()
            ?? new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40);

        HexMapDimensions defaultPlanetDims = request.GenerationVersion switch
        {
            < WorldGenerationVersion.CurrentV2 => LegacyV1DefaultPlanetDimensions,
            < WorldGenerationVersion.CurrentV4 => LegacyV2V3DefaultPlanetDimensions,
            _ => DefaultPlanetDimensions,
        };
        HexMapDimensions defaultStarDims = request.GenerationVersion < WorldGenerationVersion.CurrentV3
            ? LegacyDefaultStarSystemDimensions
            : DefaultStarSystemDimensions;
        var session = new MultiScaleCampaignSession(
            request.Seed,
            request.PlanetDimensions ?? defaultPlanetDims,
            request.StarSystemDimensions ?? defaultStarDims,
            request.GalaxyDimensions ?? DefaultGalaxyDimensions,
            initialStockpile,
            request.RivalCount,
            request.GenerationVersion);

        cancellationToken.ThrowIfCancellationRequested();

        if (request.RevealStartingSlice)
        {
            session.HomePlanetSession.Fog.RevealRadius(session.HomePlanetMap.StartingSettlerCoord, 4);
            session.HomePlanetSession.Fog.DimVisibleToExplored();
            session.HomePlanetSession.Fog.RevealRadius(
                session.HomePlanetMap.StartingSettlerCoord,
                PlanetTurnSession.SettlerVisionRadius);
        }

        return session;
    }
}
