using System.Text.Json;
using System.Text.Json.Serialization;

namespace Civitas.Application.Services;

/// <summary>
/// <see cref="ICampaignSaveService"/> backed by <see cref="System.Text.Json"/> with atomic temp-file writes and replace.
/// </summary>
[CLSCompliant(false)]
public sealed class JsonCampaignSaveService : ICampaignSaveService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <inheritdoc />
    public async Task SaveAsync(
        CampaignSaveSnapshot snapshot,
        string filePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        cancellationToken.ThrowIfCancellationRequested();

        string fullPath = Path.GetFullPath(filePath);
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = string.Concat(fullPath, ".", Guid.NewGuid().ToString("N"), ".tmp");
        try
        {
            FileStream stream = new(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                useAsync: true);
            await using (stream.ConfigureAwait(false))
            {
                await JsonSerializer.SerializeAsync(stream, snapshot, SerializerOptions, cancellationToken)
                    .ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(tempPath, fullPath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (IOException)
                {
                    // Best-effort cleanup of abandoned temporary write file.
                }
            }

            throw;
        }
    }

    /// <inheritdoc />
    public async Task<CampaignSaveSnapshot> LoadAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        cancellationToken.ThrowIfCancellationRequested();

        string fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Campaign save file not found at '{fullPath}'.", fullPath);
        }

        FileStream stream = new(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            useAsync: true);
        await using (stream.ConfigureAwait(false))
        {
            CampaignSaveSnapshot? snapshot = await JsonSerializer
                .DeserializeAsync<CampaignSaveSnapshot>(stream, SerializerOptions, cancellationToken)
                .ConfigureAwait(false);

            return snapshot ?? throw new InvalidDataException($"Save file '{fullPath}' did not contain a valid CampaignSaveSnapshot.");
        }
    }
}
