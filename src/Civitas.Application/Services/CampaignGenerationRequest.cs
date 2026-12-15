using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.World;

namespace Civitas.Application.Services;

/// <summary>
/// Parameters controlling deterministic multi-scale campaign world generation.
/// </summary>
[CLSCompliant(false)]
public sealed record CampaignGenerationRequest(
    WorldSeed Seed,
    HexMapDimensions? PlanetDimensions = null,
    HexMapDimensions? StarSystemDimensions = null,
    HexMapDimensions? GalaxyDimensions = null,
    ResourceStockpile? InitialStockpile = null,
    int RivalCount = 2,
    bool RevealStartingSlice = true,
    IGameContentCatalog? ContentCatalog = null,
    HexMapDimensions? OuterPlanetDimensions = null);
