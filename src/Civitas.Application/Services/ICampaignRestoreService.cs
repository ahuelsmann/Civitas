using Civitas.Core.Space;

namespace Civitas.Application.Services;

/// <summary>
/// Reconstructs a playable <see cref="MultiScaleCampaignSession"/> from a persisted <see cref="CampaignSaveSnapshot"/>.
/// </summary>
[CLSCompliant(false)]
public interface ICampaignRestoreService
{
    /// <summary>
    /// Reconstructs a <see cref="MultiScaleCampaignSession"/> from <paramref name="snapshot"/>.
    /// </summary>
    MultiScaleCampaignSession RestoreSession(
        CampaignSaveSnapshot snapshot,
        CampaignGenerationRequest? generationOverrides = null);
}
