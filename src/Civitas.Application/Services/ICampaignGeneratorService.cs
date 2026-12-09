using Civitas.Core.Space;

namespace Civitas.Application.Services;

/// <summary>
/// Generates deterministic <see cref="MultiScaleCampaignSession"/> instances off-thread with cancellation support.
/// </summary>
[CLSCompliant(false)]
public interface ICampaignGeneratorService
{
    /// <summary>
    /// Asynchronously generates a <see cref="MultiScaleCampaignSession"/> for <paramref name="request"/>.
    /// </summary>
    Task<MultiScaleCampaignSession> GenerateCampaignAsync(
        CampaignGenerationRequest request,
        CancellationToken cancellationToken = default);
}
