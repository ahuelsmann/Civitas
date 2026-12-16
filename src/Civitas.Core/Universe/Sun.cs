using Civitas.Core.World;

namespace Civitas.Core.Universe;

/// <summary>
/// Stellar spectral classification governing a <see cref="Sun"/>'s physical profile.
/// </summary>
public enum SunSpectralClass
{
    ClassO = 0,
    ClassB = 1,
    ClassA = 2,
    ClassF = 3,
    ClassG = 4,
    ClassK = 5,
    ClassM = 6,
    Pulsar = 7,
    RedSupergiant = 8,
    BlueHypergiant = 9,
    OrangeDwarf = 10,
    WhiteDwarf = 11,
    NeutronStar = 12,
}

/// <summary>
/// Strongly-typed visual star color classification for rendering and stellar taxonomy.
/// </summary>
public enum StarColor
{
    Blue = 0,
    Yellow = 1,
    Red = 2,
    Orange = 3,
    White = 4,
    Cyan = 5,
}

/// <summary>
/// Strongly-typed visual star size classification used to determine a star system's <see cref="StarSystem.PrimarySun"/>.
/// </summary>
public enum StarSize
{
    Small = 0,
    Large = 1,
    Supergiant = 2,
}

/// <summary>
/// Domain helpers for <see cref="SunSpectralClass"/>, <see cref="StarColor"/>, and <see cref="StarSize"/>.
/// </summary>
public static class SunSpectralClassExtensions
{
    /// <summary>
    /// Returns a human-readable stellar classification label for <paramref name="spectralClass"/>.
    /// </summary>
    public static string GetDisplayName(this SunSpectralClass spectralClass) =>
        spectralClass switch
        {
            SunSpectralClass.ClassO => "Class O Blue Giant",
            SunSpectralClass.ClassB => "Class B Blue-White Star",
            SunSpectralClass.ClassA => "Class A White Star",
            SunSpectralClass.ClassF => "Class F Yellow-White Star",
            SunSpectralClass.ClassG => "Class G Yellow Dwarf",
            SunSpectralClass.ClassK => "Class K Orange Giant",
            SunSpectralClass.ClassM => "Class M Red Dwarf",
            SunSpectralClass.Pulsar => "Millisecond Pulsar",
            SunSpectralClass.RedSupergiant => "Class M Red Supergiant",
            SunSpectralClass.BlueHypergiant => "Class O Blue Hypergiant",
            SunSpectralClass.OrangeDwarf => "Class K Orange Dwarf",
            SunSpectralClass.WhiteDwarf => "White Dwarf",
            SunSpectralClass.NeutronStar => "Neutron Star",
            _ => throw new ArgumentOutOfRangeException(
                nameof(spectralClass),
                spectralClass,
                "SunSpectralClass must be a defined enum value."),
        };

    /// <summary>
    /// Maps <paramref name="spectralClass"/> to its strongly-typed <see cref="StarColor"/>.
    /// </summary>
    public static StarColor GetStarColor(this SunSpectralClass spectralClass) =>
        spectralClass switch
        {
            SunSpectralClass.ClassO or SunSpectralClass.ClassB or SunSpectralClass.BlueHypergiant => StarColor.Blue,
            SunSpectralClass.ClassA or SunSpectralClass.WhiteDwarf => StarColor.White,
            SunSpectralClass.ClassF or SunSpectralClass.ClassG => StarColor.Yellow,
            SunSpectralClass.ClassK or SunSpectralClass.OrangeDwarf => StarColor.Orange,
            SunSpectralClass.ClassM or SunSpectralClass.RedSupergiant => StarColor.Red,
            SunSpectralClass.Pulsar or SunSpectralClass.NeutronStar => StarColor.Cyan,
            _ => throw new ArgumentOutOfRangeException(
                nameof(spectralClass),
                spectralClass,
                "SunSpectralClass must be a defined enum value."),
        };

    /// <summary>
    /// Maps <paramref name="spectralClass"/> to its strongly-typed <see cref="StarSize"/>.
    /// </summary>
    public static StarSize GetStarSize(this SunSpectralClass spectralClass) =>
        spectralClass switch
        {
            SunSpectralClass.RedSupergiant => StarSize.Supergiant,
            SunSpectralClass.BlueHypergiant or
            SunSpectralClass.ClassO or
            SunSpectralClass.ClassB or
            SunSpectralClass.ClassA or
            SunSpectralClass.ClassF or
            SunSpectralClass.ClassK => StarSize.Large,
            SunSpectralClass.ClassG or
            SunSpectralClass.OrangeDwarf or
            SunSpectralClass.ClassM or
            SunSpectralClass.WhiteDwarf or
            SunSpectralClass.Pulsar or
            SunSpectralClass.NeutronStar => StarSize.Small,
            _ => throw new ArgumentOutOfRangeException(
                nameof(spectralClass),
                spectralClass,
                "SunSpectralClass must be a defined enum value."),
        };

    /// <summary>
    /// Returns the number of galaxy hex tiles occupied by a primary star of <paramref name="spectralClass"/>
    /// (<c>4</c> for a 2x2 <see cref="SunSpectralClass.RedSupergiant"/>, <c>1</c> otherwise).
    /// </summary>
    public static int GetGalaxyFootprintSize(this SunSpectralClass spectralClass)
    {
        if (!Enum.IsDefined(spectralClass))
        {
            throw new ArgumentOutOfRangeException(
                nameof(spectralClass),
                spectralClass,
                "SunSpectralClass must be a defined enum value.");
        }

        return spectralClass == SunSpectralClass.RedSupergiant ? 4 : 1;
    }

    /// <summary>
    /// Returns the baseline <c>(RadiusScale, Luminosity)</c> relative to Sol (<c>1.0, 1.0</c>).
    /// </summary>
    public static (double RadiusScale, double Luminosity) GetBaselineProfile(this SunSpectralClass spectralClass) =>
        spectralClass switch
        {
            SunSpectralClass.ClassO => (2.10, 4.50),
            SunSpectralClass.ClassB => (1.70, 3.20),
            SunSpectralClass.ClassA => (1.40, 2.10),
            SunSpectralClass.ClassF => (1.20, 1.45),
            SunSpectralClass.ClassG => (1.00, 1.00),
            SunSpectralClass.ClassK => (1.28, 0.85),
            SunSpectralClass.ClassM => (0.62, 0.25),
            SunSpectralClass.Pulsar => (0.40, 3.80),
            SunSpectralClass.RedSupergiant => (3.40, 8.50),
            SunSpectralClass.BlueHypergiant => (2.65, 6.40),
            SunSpectralClass.OrangeDwarf => (0.82, 0.55),
            SunSpectralClass.WhiteDwarf => (0.45, 0.65),
            SunSpectralClass.NeutronStar => (0.36, 4.20),
            _ => throw new ArgumentOutOfRangeException(
                nameof(spectralClass),
                spectralClass,
                "SunSpectralClass must be a defined enum value."),
        };
}

/// <summary>
/// Immutable strongly-typed star entity inside a <see cref="StarSystem"/>,
/// occupying a unique <see cref="Coord"/> and carrying strongly-typed <see cref="Color"/> and <see cref="Size"/>.
/// </summary>
public sealed class Sun
{
    /// <summary>
    /// Initializes a validated <see cref="Sun"/> domain object.
    /// </summary>
    public Sun(
        int id,
        string name,
        SunSpectralClass spectralClass,
        HexCoord coord,
        double radiusScale,
        double luminosity,
        StarColor? color = null,
        StarSize? size = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(spectralClass))
        {
            throw new ArgumentOutOfRangeException(
                nameof(spectralClass),
                spectralClass,
                "SunSpectralClass must be a defined enum value.");
        }

        StarColor resolvedColor = color ?? spectralClass.GetStarColor();
        if (!Enum.IsDefined(resolvedColor))
        {
            throw new ArgumentOutOfRangeException(
                nameof(color),
                resolvedColor,
                "StarColor must be a defined enum value.");
        }

        StarSize resolvedSize = size ?? spectralClass.GetStarSize();
        if (!Enum.IsDefined(resolvedSize))
        {
            throw new ArgumentOutOfRangeException(
                nameof(size),
                resolvedSize,
                "StarSize must be a defined enum value.");
        }

        if (!double.IsFinite(radiusScale) || radiusScale <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(radiusScale),
                radiusScale,
                "RadiusScale must be a finite positive number.");
        }

        if (!double.IsFinite(luminosity) || luminosity <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(luminosity),
                luminosity,
                "Luminosity must be a finite positive number.");
        }

        Id = id;
        Name = name;
        SpectralClass = spectralClass;
        Color = resolvedColor;
        Size = resolvedSize;
        Coord = coord;
        RadiusScale = radiusScale;
        Luminosity = luminosity;
    }

    /// <summary>Gets the zero-based star index within its <see cref="StarSystem"/>.</summary>
    public int Id { get; }

    /// <summary>Gets the stellar designation (for example <c>"Sol"</c> or <c>"Alpha Centauri B"</c>).</summary>
    public string Name { get; }

    /// <summary>Gets the strongly-typed stellar spectral classification.</summary>
    public SunSpectralClass SpectralClass { get; }

    /// <summary>Gets the strongly-typed visual star color (blue, yellow, red, orange, white, or cyan).</summary>
    public StarColor Color { get; }

    /// <summary>Gets the strongly-typed visual star size (<see cref="StarSize.Small"/>, <see cref="StarSize.Large"/>, or <see cref="StarSize.Supergiant"/>).</summary>
    public StarSize Size { get; }

    /// <summary>Gets the number of galaxy hex tiles occupied by this star when it is the primary star (<c>4</c> for a 2x2 Red Supergiant, <c>1</c> otherwise).</summary>
    public int FootprintSize => SpectralClass.GetGalaxyFootprintSize();

    /// <summary>Gets the unique star-system hex coordinate occupied by this star.</summary>
    public HexCoord Coord { get; }

    /// <summary>Gets the solar radius multiplier relative to Sol (<c>1.0</c>).</summary>
    public double RadiusScale { get; }

    /// <summary>Gets the solar luminosity multiplier relative to Sol (<c>1.0</c>).</summary>
    public double Luminosity { get; }
}
