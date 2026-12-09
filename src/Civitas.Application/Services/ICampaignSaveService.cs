namespace Civitas.Application.Services;

/// <summary>
/// Persists and loads <see cref="CampaignSaveSnapshot"/> payloads asynchronously with cancellation support.
/// </summary>
[CLSCompliant(false)]
public interface ICampaignSaveService
{
    /// <summary>
    /// Atomically writes <paramref name="snapshot"/> to <paramref name="filePath"/>.
    /// </summary>
    Task SaveAsync(
        CampaignSaveSnapshot snapshot,
        string filePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads and validates a <see cref="CampaignSaveSnapshot"/> from <paramref name="filePath"/>.
    /// </summary>
    Task<CampaignSaveSnapshot> LoadAsync(
        string filePath,
        CancellationToken cancellationToken = default);
}
