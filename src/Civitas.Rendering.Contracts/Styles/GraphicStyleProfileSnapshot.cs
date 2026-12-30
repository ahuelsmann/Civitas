namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Serializable immutable snapshot of any <see cref="IGraphicStyleProfile"/>.
/// </summary>
public sealed record GraphicStyleProfileSnapshot(
    string Id,
    string DisplayName,
    string Description,
    LightingProfile Lighting,
    WaterStyleProfile Water,
    AtmosphereProfile Atmosphere) : IGraphicStyleProfile
{
    public static GraphicStyleProfileSnapshot FromProfile(IGraphicStyleProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        return profile as GraphicStyleProfileSnapshot ?? new GraphicStyleProfileSnapshot(
            profile.Id,
            profile.DisplayName,
            profile.Description,
            profile.Lighting,
            profile.Water,
            profile.Atmosphere);
    }
}
