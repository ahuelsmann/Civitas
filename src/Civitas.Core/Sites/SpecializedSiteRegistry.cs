using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Sites;

/// <summary>
/// Manages all specialized planetary sites and multi-tier settlements on a planet,
/// enforcing terrain placement rules, atomic resource spending, upgrades, yield rollups,
/// and Fog/concealment visibility filtering.
/// </summary>
public sealed class SpecializedSiteRegistry
{
    private readonly TerrainKind[] _terrain;
    private readonly Dictionary<int, SpecializedSiteState> _sitesByTileIndex = [];
    private readonly Dictionary<int, SpecializedSiteState> _sitesById = [];
    private readonly List<SpecializedSiteState> _orderedSites = [];
    private int _nextSiteId = 1;

    /// <summary>
    /// Initializes a <see cref="SpecializedSiteRegistry"/> bound to planetary <paramref name="dimensions"/>
    /// and a defensive copy of <paramref name="terrain"/>.
    /// </summary>
    public SpecializedSiteRegistry(HexMapDimensions dimensions, ReadOnlySpan<TerrainKind> terrain)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        if (terrain.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} terrain tiles for {dimensions.Width}x{dimensions.Height} map, got {terrain.Length}.",
                nameof(terrain));
        }

        _terrain = new TerrainKind[terrain.Length];
        for (int i = 0; i < terrain.Length; i++)
        {
            if (!Enum.IsDefined(terrain[i]))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(terrain),
                    terrain[i],
                    $"Terrain tile at index {i} must be a defined TerrainKind.");
            }

            _terrain[i] = terrain[i];
        }

        Dimensions = dimensions;
    }

    /// <summary>Gets the planetary map dimensions.</summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>Gets all established specialized sites in deterministic creation order.</summary>
    public IReadOnlyList<SpecializedSiteState> AllSites => _orderedSites;

    /// <summary>Gets the total number of established specialized sites.</summary>
    public int Count => _orderedSites.Count;

    /// <summary>
    /// Attempts to retrieve the specialized site located at <paramref name="coord"/>.
    /// </summary>
    public bool TryGetSiteAt(HexCoord coord, [NotNullWhen(true)] out SpecializedSiteState? site)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out _))
        {
            site = null;
            return false;
        }

        return _sitesByTileIndex.TryGetValue(tileIndex, out site);
    }

    /// <summary>
    /// Attempts to retrieve a specialized site by its unique <paramref name="siteId"/>.
    /// </summary>
    public bool TryGetSiteById(int siteId, [NotNullWhen(true)] out SpecializedSiteState? site) =>
        _sitesById.TryGetValue(siteId, out site);

    /// <summary>
    /// Returns whether <paramref name="coord"/> is a valid, unoccupied, passable land tile
    /// for establishing <paramref name="kind"/> (and optionally affordable from <paramref name="stockpile"/>).
    /// </summary>
    public bool CanEstablishSite(
        HexCoord coord,
        SpecializedSiteKind kind,
        ResourceStockpile? stockpile = null)
    {
        if (!Enum.IsDefined(kind))
        {
            return false;
        }

        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out _))
        {
            return false;
        }

        if (!_terrain[tileIndex].IsPassableByLandUnit() || _sitesByTileIndex.ContainsKey(tileIndex))
        {
            return false;
        }

        if (stockpile is not null)
        {
            ResourceYield cost = SpecializedSiteCatalog.GetSpec(kind).BuildCost;
            foreach (ResourceKind resourceKind in ResourceKindExtensions.All)
            {
                if (stockpile.Get(resourceKind) < cost.Get(resourceKind))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Restores previously persisted <see cref="SpecializedSiteState"/> entries into this registry.
    /// </summary>
    public void RestoreSites(IEnumerable<SpecializedSiteState> sites)
    {
        ArgumentNullException.ThrowIfNull(sites);

        var validated = new List<(int TileIndex, SpecializedSiteState State)>();
        var seenIds = new HashSet<int>();
        var seenTileIndices = new HashSet<int>();
        int maxId = 0;
        foreach (SpecializedSiteState site in sites)
        {
            ArgumentNullException.ThrowIfNull(site);
            if (!Enum.IsDefined(site.Kind))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(sites),
                    site.Kind,
                    "SpecializedSiteKind must be a defined enum value.");
            }

            if (!seenIds.Add(site.Id))
            {
                throw new ArgumentException($"Duplicate specialized site ID {site.Id} in restore payload.", nameof(sites));
            }

            int tileIndex = Dimensions.ResolveAxialIndex(site.Position, out HexCoord canonicalCoord);
            if (!seenTileIndices.Add(tileIndex))
            {
                throw new ArgumentException($"Duplicate specialized site tile coordinate {canonicalCoord} in restore payload.", nameof(sites));
            }

            SpecializedSiteState normalized = site.Position == canonicalCoord
                ? site
                : site with { Position = canonicalCoord };
            validated.Add((tileIndex, normalized));
            if (normalized.Id > maxId)
            {
                maxId = normalized.Id;
            }
        }

        _sitesByTileIndex.Clear();
        _sitesById.Clear();
        _orderedSites.Clear();
        foreach ((int tileIndex, SpecializedSiteState state) in validated)
        {
            _sitesByTileIndex[tileIndex] = state;
            _sitesById[state.Id] = state;
            _orderedSites.Add(state);
        }

        _nextSiteId = maxId + 1;
    }

    /// <summary>
    /// Attempts to establish a specialized site of <paramref name="kind"/> at <paramref name="coord"/>,
    /// validating terrain passability, single-site occupancy, and atomically spending <see cref="SpecializedSiteSpec.BuildCost"/>.
    /// </summary>
    public bool TryEstablishSite(
        string ownerCivId,
        HexCoord coord,
        SpecializedSiteKind kind,
        int currentTurn,
        ResourceStockpile stockpile,
        string? customName = null) =>
        TryEstablishSite(ownerCivId, coord, kind, currentTurn, stockpile, customName, out _);

    /// <summary>
    /// Attempts to establish a specialized site of <paramref name="kind"/> at <paramref name="coord"/>,
    /// returning the created <see cref="SpecializedSiteState"/> via <paramref name="established"/>.
    /// </summary>
    public bool TryEstablishSite(
        string ownerCivId,
        HexCoord coord,
        SpecializedSiteKind kind,
        int currentTurn,
        ResourceStockpile stockpile,
        string? customName,
        [NotNullWhen(true)] out SpecializedSiteState? established)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);
        ArgumentOutOfRangeException.ThrowIfLessThan(currentTurn, 1);
        ArgumentNullException.ThrowIfNull(stockpile);

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "SpecializedSiteKind must be a defined enum value.");
        }

        established = null;
        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord))
        {
            return false;
        }

        if (!_terrain[tileIndex].IsPassableByLandUnit() || _sitesByTileIndex.ContainsKey(tileIndex))
        {
            return false;
        }

        SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(kind);
        if (!stockpile.TrySpend(spec.BuildCost))
        {
            return false;
        }

        int siteId = _nextSiteId++;
        string resolvedName = string.IsNullOrWhiteSpace(customName)
            ? FormatDefaultSiteName(spec, canonicalCoord)
            : customName.Trim();

        var state = new SpecializedSiteState(
            id: siteId,
            kind: kind,
            ownerCivId: ownerCivId,
            position: canonicalCoord,
            name: resolvedName,
            foundedTurn: currentTurn,
            isConcealed: spec.IsConcealed,
            isRevealedToRivals: false);

        _sitesByTileIndex[tileIndex] = state;
        _sitesById[siteId] = state;
        _orderedSites.Add(state);
        established = state;
        return true;
    }

    /// <summary>
    /// Attempts to upgrade an existing specialized site at <paramref name="coord"/> along its
    /// <see cref="SpecializedSiteSpec.UpgradeTarget"/> path (such as <c>Outpost -&gt; SmallCity -&gt; LargeCity</c>),
    /// atomically spending the incremental upgrade cost from <paramref name="stockpile"/>.
    /// </summary>
    public bool TryUpgradeSite(HexCoord coord, ResourceStockpile stockpile) =>
        TryUpgradeSite(coord, stockpile, out _);

    /// <summary>
    /// Attempts to upgrade an existing specialized site at <paramref name="coord"/> along its
    /// <see cref="SpecializedSiteSpec.UpgradeTarget"/> path, returning the updated state via <paramref name="upgraded"/>.
    /// </summary>
    public bool TryUpgradeSite(
        HexCoord coord,
        ResourceStockpile stockpile,
        [NotNullWhen(true)] out SpecializedSiteState? upgraded)
    {
        ArgumentNullException.ThrowIfNull(stockpile);

        upgraded = null;
        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            !_sitesByTileIndex.TryGetValue(tileIndex, out SpecializedSiteState? existing))
        {
            return false;
        }

        SpecializedSiteSpec currentSpec = SpecializedSiteCatalog.GetSpec(existing.Kind);
        if (currentSpec.UpgradeTarget is not { } targetKind ||
            !SpecializedSiteCatalog.TryGetUpgradeCost(existing.Kind, out ResourceYield upgradeCost))
        {
            return false;
        }

        if (!stockpile.TrySpend(upgradeCost))
        {
            return false;
        }

        SpecializedSiteSpec targetSpec = SpecializedSiteCatalog.GetSpec(targetKind);
        string updatedName = string.Equals(existing.Name, FormatDefaultSiteName(currentSpec, canonicalCoord), StringComparison.Ordinal)
            ? FormatDefaultSiteName(targetSpec, canonicalCoord)
            : existing.Name;

        SpecializedSiteState nextState = existing with
        {
            Kind = targetKind,
            Name = updatedName,
            IsConcealed = targetSpec.IsConcealed,
        };

        ReplaceStoredSite(tileIndex, nextState);
        upgraded = nextState;
        return true;
    }

    /// <summary>
    /// Marks a concealed site at <paramref name="coord"/> as exposed to rival observation.
    /// </summary>
    public bool TryRevealConcealedSite(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out _) ||
            !_sitesByTileIndex.TryGetValue(tileIndex, out SpecializedSiteState? existing) ||
            !existing.IsConcealed ||
            existing.IsRevealedToRivals)
        {
            return false;
        }

        ReplaceStoredSite(tileIndex, existing with { IsRevealedToRivals = true });
        return true;
    }

    /// <summary>
    /// Returns all specialized sites owned by <paramref name="ownerCivId"/> in creation order.
    /// </summary>
    public IReadOnlyList<SpecializedSiteState> GetSitesByOwner(string ownerCivId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);

        var owned = new List<SpecializedSiteState>();
        foreach (SpecializedSiteState site in _orderedSites)
        {
            if (string.Equals(site.OwnerCivId, ownerCivId, StringComparison.Ordinal))
            {
                owned.Add(site);
            }
        }

        return owned;
    }

    /// <summary>
    /// Returns whether <paramref name="ownerCivId"/> operates an active <see cref="SpecializedSiteKind.IntelligenceHeadquarters"/>.
    /// </summary>
    public bool HasCounterIntelligence(string ownerCivId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);

        foreach (SpecializedSiteState site in _orderedSites)
        {
            if (site.Kind == SpecializedSiteKind.IntelligenceHeadquarters &&
                string.Equals(site.OwnerCivId, ownerCivId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Calculates the per-turn base and border-tariff bonus <see cref="ResourceYield"/> produced by
    /// the specialized site at <paramref name="coord"/>, or <see cref="ResourceYield.Zero"/> if absent.
    /// </summary>
    public ResourceYield CalculateSiteBonusYield(HexCoord coord)
    {
        if (!TryGetSiteAt(coord, out SpecializedSiteState? site))
        {
            return ResourceYield.Zero;
        }

        SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(site.Kind);
        return spec.BorderTariffBonus > 0
            ? spec.BaseYieldPerTurn.WithAdded(ResourceKind.Credits, spec.BorderTariffBonus)
            : spec.BaseYieldPerTurn;
    }

    /// <summary>
    /// Sums the per-turn <see cref="SpecializedSiteSpec.BorderTariffBonus"/> across all sites owned by <paramref name="ownerCivId"/>.
    /// </summary>
    public int CalculateTotalBorderTariffBonus(string ownerCivId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);

        int bonus = 0;
        foreach (SpecializedSiteState site in _orderedSites)
        {
            if (string.Equals(site.OwnerCivId, ownerCivId, StringComparison.Ordinal))
            {
                bonus = checked(bonus + SpecializedSiteCatalog.GetSpec(site.Kind).BorderTariffBonus);
            }
        }

        return bonus;
    }

    /// <summary>
    /// Sums the per-turn <see cref="SpecializedSiteSpec.GarrisonUpkeepCredits"/> across all sites owned by <paramref name="ownerCivId"/>.
    /// </summary>
    public int CalculateTotalGarrisonUpkeep(string ownerCivId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);

        int upkeep = 0;
        foreach (SpecializedSiteState site in _orderedSites)
        {
            if (string.Equals(site.OwnerCivId, ownerCivId, StringComparison.Ordinal))
            {
                upkeep = checked(upkeep + SpecializedSiteCatalog.GetSpec(site.Kind).GarrisonUpkeepCredits);
            }
        }

        return upkeep;
    }

    /// <summary>
    /// Gets the defensive bonus at <paramref name="coord"/>, or <c>0</c> if no site occupies that hex.
    /// </summary>
    public int GetDefenseBonusAt(HexCoord coord) =>
        TryGetSiteAt(coord, out SpecializedSiteState? site)
            ? SpecializedSiteCatalog.GetSpec(site.Kind).DefenseBonus
            : 0;

    /// <summary>
    /// Sums the <see cref="SpecializedSiteSpec.DefenseBonus"/> across all sites owned by <paramref name="ownerCivId"/>.
    /// </summary>
    public int GetTotalDefenseBonus(string ownerCivId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerCivId);

        int total = 0;
        foreach (SpecializedSiteState site in _orderedSites)
        {
            if (string.Equals(site.OwnerCivId, ownerCivId, StringComparison.Ordinal))
            {
                total = checked(total + SpecializedSiteCatalog.GetSpec(site.Kind).DefenseBonus);
            }
        }

        return total;
    }

    /// <summary>
    /// Filters all specialized sites for visibility to <paramref name="observerCivId"/> through
    /// <paramref name="observerFog"/>. Concealed sites (such as <see cref="SpecializedSiteKind.SecretResearchFacility"/>)
    /// remain hidden from foreign observers unless <see cref="SpecializedSiteState.IsRevealedToRivals"/> is
    /// <see langword="true"/> or <paramref name="hasCounterIntel"/> is <see langword="true"/> on a revealed tile.
    /// </summary>
    public IReadOnlyList<SpecializedSiteState> GetSitesVisibleTo(
        string observerCivId,
        FogGrid observerFog,
        bool hasCounterIntel = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(observerCivId);
        ArgumentNullException.ThrowIfNull(observerFog);
        if (!Equals(observerFog.Dimensions, Dimensions))
        {
            throw new ArgumentException(
                "Observer FogGrid dimensions must match SpecializedSiteRegistry dimensions.",
                nameof(observerFog));
        }

        var visible = new List<SpecializedSiteState>();
        foreach (SpecializedSiteState site in _orderedSites)
        {
            if (string.Equals(site.OwnerCivId, observerCivId, StringComparison.Ordinal))
            {
                visible.Add(site);
                continue;
            }

            if (!observerFog.TryGetVisibility(site.Position, out VisibilityState vis) ||
                vis == VisibilityState.Unexplored)
            {
                continue;
            }

            if (site.IsConcealed && !site.IsRevealedToRivals && !hasCounterIntel)
            {
                continue;
            }

            visible.Add(site);
        }

        return visible;
    }

    private void ReplaceStoredSite(int tileIndex, SpecializedSiteState updated)
    {
        _sitesByTileIndex[tileIndex] = updated;
        _sitesById[updated.Id] = updated;
        for (int i = 0; i < _orderedSites.Count; i++)
        {
            if (_orderedSites[i].Id == updated.Id)
            {
                _orderedSites[i] = updated;
                break;
            }
        }
    }

    private static string FormatDefaultSiteName(SpecializedSiteSpec spec, HexCoord canonicalCoord)
    {
        (int col, int row) = canonicalCoord.ToOffset();
        return string.Create(CultureInfo.InvariantCulture, $"{spec.DisplayName} ({col}, {row})");
    }
}
