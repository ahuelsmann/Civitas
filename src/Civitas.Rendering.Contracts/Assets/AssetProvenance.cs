namespace Civitas.Rendering.Contracts.Assets;

/// <summary>
/// Provenance metadata certifying an asset's origin and license compliance.
/// </summary>
public sealed record AssetProvenance(
    string SourceName,
    string Author,
    AssetLicenseKind License,
    string? SourceReference = null);
