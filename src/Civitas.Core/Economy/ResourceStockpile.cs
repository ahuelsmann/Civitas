namespace Civitas.Core.Economy;

/// <summary>
/// Validated resource reserve tracking balances across all 7 planetary and space <see cref="ResourceKind"/> values.
/// </summary>
public sealed class ResourceStockpile
{
    private readonly int[] _balances = new int[ResourceKindExtensions.All.Count];

    /// <summary>
    /// Gets the ordered list of all tracked <see cref="ResourceKind"/> values.
    /// </summary>
    public static IReadOnlyList<ResourceKind> AllKinds => ResourceKindExtensions.All;

    /// <summary>
    /// Initializes an empty <see cref="ResourceStockpile"/> with zero in all categories.
    /// </summary>
    public ResourceStockpile()
    {
    }

    /// <summary>
    /// Initializes a <see cref="ResourceStockpile"/> seeded with the balances from <paramref name="initial"/>.
    /// </summary>
    public ResourceStockpile(ResourceYield initial)
        : this(
            initial.Food,
            initial.Materials,
            initial.Energy,
            initial.Credits,
            initial.SpaceMetals,
            initial.FusionFuel,
            initial.Exotics)
    {
    }

    /// <summary>
    /// Initializes a <see cref="ResourceStockpile"/> with validated non-negative starting balances.
    /// </summary>
    public ResourceStockpile(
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

        _balances[(int)ResourceKind.Food] = food;
        _balances[(int)ResourceKind.Materials] = materials;
        _balances[(int)ResourceKind.Energy] = energy;
        _balances[(int)ResourceKind.Credits] = credits;
        _balances[(int)ResourceKind.SpaceMetals] = spaceMetals;
        _balances[(int)ResourceKind.FusionFuel] = fusionFuel;
        _balances[(int)ResourceKind.Exotics] = exotics;
    }

    /// <summary>
    /// Gets the current balance for <paramref name="kind"/>.
    /// </summary>
    public int Get(ResourceKind kind)
    {
        ValidateKind(kind);
        return _balances[(int)kind];
    }

    /// <summary>
    /// Adds a non-negative <paramref name="amount"/> to <paramref name="kind"/> with checked overflow protection.
    /// </summary>
    public void Add(ResourceKind kind, int amount)
    {
        ValidateKind(kind);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        int index = (int)kind;
        _balances[index] = checked(_balances[index] + amount);
    }

    /// <summary>
    /// Attempts to spend a non-negative <paramref name="amount"/> of <paramref name="kind"/>,
    /// returning <see langword="false"/> without mutating state when funds are insufficient.
    /// </summary>
    public bool TrySpend(ResourceKind kind, int amount)
    {
        ValidateKind(kind);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        int index = (int)kind;
        if (_balances[index] < amount)
        {
            return false;
        }

        _balances[index] -= amount;
        return true;
    }

    /// <summary>
    /// Returns whether all resource balances in this stockpile are at least <paramref name="cost"/>.
    /// </summary>
    public bool CanAfford(ResourceYield cost) =>
        _balances[(int)ResourceKind.Food] >= cost.Food &&
        _balances[(int)ResourceKind.Materials] >= cost.Materials &&
        _balances[(int)ResourceKind.Energy] >= cost.Energy &&
        _balances[(int)ResourceKind.Credits] >= cost.Credits &&
        _balances[(int)ResourceKind.SpaceMetals] >= cost.SpaceMetals &&
        _balances[(int)ResourceKind.FusionFuel] >= cost.FusionFuel &&
        _balances[(int)ResourceKind.Exotics] >= cost.Exotics;

    /// <summary>
    /// Atomically attempts to spend all resource amounts in <paramref name="cost"/>,
    /// returning <see langword="false"/> without mutating any balance if any resource is insufficient.
    /// </summary>
    public bool TrySpend(ResourceYield cost)
    {
        if (!CanAfford(cost))
        {
            return false;
        }

        _balances[(int)ResourceKind.Food] -= cost.Food;
        _balances[(int)ResourceKind.Materials] -= cost.Materials;
        _balances[(int)ResourceKind.Energy] -= cost.Energy;
        _balances[(int)ResourceKind.Credits] -= cost.Credits;
        _balances[(int)ResourceKind.SpaceMetals] -= cost.SpaceMetals;
        _balances[(int)ResourceKind.FusionFuel] -= cost.FusionFuel;
        _balances[(int)ResourceKind.Exotics] -= cost.Exotics;
        return true;
    }

    /// <summary>
    /// Atomically adds all resource amounts from <paramref name="yield"/> with checked overflow protection.
    /// </summary>
    public void AddYields(ResourceYield yield)
    {
        int nextFood = checked(_balances[(int)ResourceKind.Food] + yield.Food);
        int nextMaterials = checked(_balances[(int)ResourceKind.Materials] + yield.Materials);
        int nextEnergy = checked(_balances[(int)ResourceKind.Energy] + yield.Energy);
        int nextCredits = checked(_balances[(int)ResourceKind.Credits] + yield.Credits);
        int nextSpaceMetals = checked(_balances[(int)ResourceKind.SpaceMetals] + yield.SpaceMetals);
        int nextFusionFuel = checked(_balances[(int)ResourceKind.FusionFuel] + yield.FusionFuel);
        int nextExotics = checked(_balances[(int)ResourceKind.Exotics] + yield.Exotics);

        _balances[(int)ResourceKind.Food] = nextFood;
        _balances[(int)ResourceKind.Materials] = nextMaterials;
        _balances[(int)ResourceKind.Energy] = nextEnergy;
        _balances[(int)ResourceKind.Credits] = nextCredits;
        _balances[(int)ResourceKind.SpaceMetals] = nextSpaceMetals;
        _balances[(int)ResourceKind.FusionFuel] = nextFusionFuel;
        _balances[(int)ResourceKind.Exotics] = nextExotics;
    }

    internal void AddYieldsSaturating(ResourceYield yield)
    {
        foreach (ResourceKind kind in ResourceKindExtensions.All)
        {
            int index = (int)kind;
            _balances[index] = (int)Math.Min((long)_balances[index] + yield.Get(kind), int.MaxValue);
        }
    }

    /// <summary>
    /// Returns an immutable <see cref="ResourceYield"/> snapshot of all current stockpile balances.
    /// </summary>
    public ResourceYield ToYield() =>
        new(
            food: _balances[(int)ResourceKind.Food],
            materials: _balances[(int)ResourceKind.Materials],
            energy: _balances[(int)ResourceKind.Energy],
            credits: _balances[(int)ResourceKind.Credits],
            spaceMetals: _balances[(int)ResourceKind.SpaceMetals],
            fusionFuel: _balances[(int)ResourceKind.FusionFuel],
            exotics: _balances[(int)ResourceKind.Exotics]);

    /// <summary>
    /// Replaces all stockpile balances with the non-negative values in <paramref name="balances"/>.
    /// </summary>
    public void SetBalances(ResourceYield balances)
    {
        _balances[(int)ResourceKind.Food] = balances.Food;
        _balances[(int)ResourceKind.Materials] = balances.Materials;
        _balances[(int)ResourceKind.Energy] = balances.Energy;
        _balances[(int)ResourceKind.Credits] = balances.Credits;
        _balances[(int)ResourceKind.SpaceMetals] = balances.SpaceMetals;
        _balances[(int)ResourceKind.FusionFuel] = balances.FusionFuel;
        _balances[(int)ResourceKind.Exotics] = balances.Exotics;
    }

    /// <summary>
    /// Creates an independent copy of this <see cref="ResourceStockpile"/>.
    /// </summary>
    public ResourceStockpile Clone() => new(ToYield());

    private static void ValidateKind(ResourceKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "ResourceKind must be a defined enum value.");
        }
    }
}
