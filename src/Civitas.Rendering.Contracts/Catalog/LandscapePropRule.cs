namespace Civitas.Rendering.Contracts.Catalog;

/// <summary>
/// Data-driven prop placement rule referencing a validated AssetId from <see cref="Assets.ShowcaseAssetManifest"/>.
/// </summary>
public sealed record LandscapePropRule(
    string AssetId,
    int MinCount,
    int MaxCount,
    float ScaleMin,
    float ScaleMax,
    float TargetHeightMeters,
    float SinkMeters,
    float SpreadRadius,
    bool AllowOnWater = false);
