namespace Civitas.Rendering.Contracts.Assets;

/// <summary>
/// Aggregated result of validating one or more <see cref="TileAssetDescriptor"/> entries.
/// </summary>
public sealed record AssetValidationResult(bool IsValid, IReadOnlyList<string> Errors);
