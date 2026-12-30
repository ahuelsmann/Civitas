namespace Civitas.Rendering.Contracts.Styles;

/// <summary>
/// Pluggable visual art-direction contract decoupling rendering style from world simulation data.
/// </summary>
public interface IGraphicStyleProfile
{
    string Id { get; }

    string DisplayName { get; }

    string Description { get; }

    LightingProfile Lighting { get; }

    WaterStyleProfile Water { get; }

    AtmosphereProfile Atmosphere { get; }
}
