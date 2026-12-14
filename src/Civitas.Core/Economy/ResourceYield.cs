namespace Civitas.Core.Economy;

/// <summary>
/// Immutable, non-negative resource delta across all 7 strategic <see cref="ResourceKind"/> categories.
/// </summary>
public readonly record struct ResourceYield
{
    /// <summary>
    /// A yield with zero in every resource category.
    /// </summary>
    public static ResourceYield Zero => default;

    /// <summary>
    /// Initializes a validated non-negative <see cref="ResourceYield"/>.
    /// </summary>
    public ResourceYield(
        int food = 0,
        int materials = 0,
        int energy = 0,
        int credits = 0,
        int spaceMetals = 0,
        int fusionFuel = 0,
        int exotics = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(food);
        ArgumentOutOfRangeException.ThrowIfNegative(materials);
        ArgumentOutOfRangeException.ThrowIfNegative(energy);
        ArgumentOutOfRangeException.ThrowIfNegative(credits);
        ArgumentOutOfRangeException.ThrowIfNegative(spaceMetals);
        ArgumentOutOfRangeException.ThrowIfNegative(fusionFuel);
        ArgumentOutOfRangeException.ThrowIfNegative(exotics);

        Food = food;
        Materials = materials;
        Energy = energy;
        Credits = credits;
        SpaceMetals = spaceMetals;
        FusionFuel = fusionFuel;
        Exotics = exotics;
    }

    /// <summary>Gets the planetary Food yield.</summary>
    public int Food { get; }

    /// <summary>Gets the planetary Materials yield.</summary>
    public int Materials { get; }

    /// <summary>Gets the planetary Energy yield.</summary>
    public int Energy { get; }

    /// <summary>Gets the planetary Credits yield.</summary>
    public int Credits { get; }

    /// <summary>Gets the Space Metals yield.</summary>
    public int SpaceMetals { get; }

    /// <summary>Gets the Fusion Fuel yield.</summary>
    public int FusionFuel { get; }

    /// <summary>Gets the Exotics yield.</summary>
    public int Exotics { get; }

    /// <summary>Gets the combined planetary resource total.</summary>
    public int TotalPlanetary => checked(Food + Materials + Energy + Credits);

    /// <summary>Gets the combined space resource total.</summary>
    public int TotalSpace => checked(SpaceMetals + FusionFuel + Exotics);

    /// <summary>Gets the combined total across all 7 resource kinds.</summary>
    public int Total => checked(TotalPlanetary + TotalSpace);

    /// <summary>
    /// Creates a <see cref="ResourceYield"/> containing <paramref name="amount"/> of <paramref name="kind"/>.
    /// </summary>
    public static ResourceYield For(ResourceKind kind, int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        return kind switch
        {
            ResourceKind.Food => new ResourceYield(food: amount),
            ResourceKind.Materials => new ResourceYield(materials: amount),
            ResourceKind.Energy => new ResourceYield(energy: amount),
            ResourceKind.Credits => new ResourceYield(credits: amount),
            ResourceKind.SpaceMetals => new ResourceYield(spaceMetals: amount),
            ResourceKind.FusionFuel => new ResourceYield(fusionFuel: amount),
            ResourceKind.Exotics => new ResourceYield(exotics: amount),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "ResourceKind must be a defined enum value."),
        };
    }

    /// <summary>
    /// Gets the yield amount for <paramref name="kind"/>.
    /// </summary>
    public int Get(ResourceKind kind) =>
        kind switch
        {
            ResourceKind.Food => Food,
            ResourceKind.Materials => Materials,
            ResourceKind.Energy => Energy,
            ResourceKind.Credits => Credits,
            ResourceKind.SpaceMetals => SpaceMetals,
            ResourceKind.FusionFuel => FusionFuel,
            ResourceKind.Exotics => Exotics,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "ResourceKind must be a defined enum value."),
        };

    /// <summary>
    /// Returns a new <see cref="ResourceYield"/> with <paramref name="other"/> added using checked arithmetic.
    /// </summary>
    public ResourceYield Add(ResourceYield other) =>
        new(
            food: checked(Food + other.Food),
            materials: checked(Materials + other.Materials),
            energy: checked(Energy + other.Energy),
            credits: checked(Credits + other.Credits),
            spaceMetals: checked(SpaceMetals + other.SpaceMetals),
            fusionFuel: checked(FusionFuel + other.FusionFuel),
            exotics: checked(Exotics + other.Exotics));

    /// <summary>
    /// Returns a new <see cref="ResourceYield"/> with <paramref name="other"/> added using saturating arithmetic
    /// clamped at <see cref="int.MaxValue"/>.
    /// </summary>
    public ResourceYield AddSaturating(ResourceYield other) =>
        new(
            food: (int)Math.Min((long)Food + other.Food, int.MaxValue),
            materials: (int)Math.Min((long)Materials + other.Materials, int.MaxValue),
            energy: (int)Math.Min((long)Energy + other.Energy, int.MaxValue),
            credits: (int)Math.Min((long)Credits + other.Credits, int.MaxValue),
            spaceMetals: (int)Math.Min((long)SpaceMetals + other.SpaceMetals, int.MaxValue),
            fusionFuel: (int)Math.Min((long)FusionFuel + other.FusionFuel, int.MaxValue),
            exotics: (int)Math.Min((long)Exotics + other.Exotics, int.MaxValue));

    /// <summary>
    /// Returns a new <see cref="ResourceYield"/> with <paramref name="amount"/> added to <paramref name="kind"/>.
    /// </summary>
    public ResourceYield WithAdded(ResourceKind kind, int amount) =>
        Add(For(kind, amount));

    /// <summary>
    /// Adds two <see cref="ResourceYield"/> values using checked arithmetic.
    /// </summary>
    public static ResourceYield operator +(ResourceYield left, ResourceYield right) =>
        left.Add(right);
}
