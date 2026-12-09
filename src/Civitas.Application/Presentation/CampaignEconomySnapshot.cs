using Civitas.Core.Economy;

namespace Civitas.Application.Presentation;

/// <summary>
/// Combined empire stockpile and per-turn yield snapshot presented by the HUD and economy ledgers.
/// </summary>
public readonly record struct CampaignEconomySnapshot(
    ResourceYield Stockpile,
    ResourceYield YieldPerTurn);
