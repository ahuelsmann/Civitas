using Civitas.Core.Generation;
using Civitas.Core.Simulation;

namespace Civitas.Core.Space;

/// <summary>
/// Lazily materialized planetary colony pairing its celestial <see cref="PlanetDescriptor"/>,
/// deterministic <see cref="PlanetMap"/>, and live <see cref="PlanetTurnSession"/>.
/// </summary>
[CLSCompliant(false)]
public sealed class ColonizedBody
{
    /// <summary>
    /// Initializes a colonized planetary body record.
    /// </summary>
    public ColonizedBody(PlanetDescriptor descriptor, PlanetMap map, PlanetTurnSession session)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(session);

        Descriptor = descriptor;
        Map = map;
        Session = session;
    }

    /// <summary>Gets the celestial descriptor including deterministic <see cref="PlanetDescriptor.PlanetSeed"/>.</summary>
    public PlanetDescriptor Descriptor { get; }

    /// <summary>Gets the lazily generated planetary hex map.</summary>
    public PlanetMap Map { get; }

    /// <summary>Gets the live turn simulation for this colonized planet or moon.</summary>
    public PlanetTurnSession Session { get; }
}
