namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Built-in pluggable style profile registry.
/// </summary>
public static class GraphicStyleProfiles
{
    public static IGraphicStyleProfile Default => TinyGladeStylizedProfile.Instance;

    public static IReadOnlyList<IGraphicStyleProfile> All { get; } =
    [
        TinyGladeStylizedProfile.Instance,
        ExoplanetWegCProfile.Instance,
        MarsWegCProfile.Instance,
        MoonWegCProfile.Instance,
        EuropaWegCProfile.Instance,
        TitanWegCProfile.Instance,
        MiniatureWorldsLeckerbissenProfile.Instance,
        SunlitCartographicProfile.Instance,
        PainterlyPbrFusionProfile.Instance,
    ];

    public static IGraphicStyleProfile? FindById(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (int i = 0; i < All.Count; i++)
        {
            if (string.Equals(All[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return All[i];
            }
        }

        return null;
    }
}
