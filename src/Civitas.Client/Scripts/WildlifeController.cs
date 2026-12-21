using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal enum WildlifeSpecies
{
    SoaringBird = 0,
    Mammoth = 1,
    SabertoothTiger = 2,
    Lion = 3,
    Gazelle = 4,
    Deer = 5,
    Scorpion = 6,
    DesertSpider = 7,
    Penguin = 8,
    PolarBear = 9,
    Elephant = 10,
    Camel = 11,
    Reindeer = 12,
    JungleMonkey = 13,
    JungleSnake = 14,
}

/// <summary>
/// Builds and updates lightweight GPU-instanced (<see cref="MultiMeshInstance3D"/>) wildlife populations
/// on living terrestrial planets: soaring bird flocks at cloud altitude, Stone Age megafauna
/// (Mammoths and Sabertooth Tigers prior to the Space Era), and biome-appropriate herds and critters.
/// Never spawns wildlife on Moon, Mars, or barren airless worlds.
/// </summary>
internal sealed partial class WildlifeController : IDisposable
{
    private readonly ShaderMaterial _birdMaterial;
    private readonly ShaderMaterial _wildlifeMaterial;
    private readonly ShaderMaterial _microCritterMaterial;
    private readonly Dictionary<WildlifeSpecies, ArrayMesh> _speciesMeshes = [];
    private readonly HashSet<WildlifeSpecies> _libraryOwnedSpecies = [];
    private readonly Dictionary<Node3D, string> _rootCacheKeys = new(ReferenceEqualityComparer.Instance);
    private Node3D? _activeWildlifeRoot;
    private Node3D? _lastLodRoot;
    private bool? _lastMicroVisible;
    private float _lastMicroZoomScale = -1.0f;
    private string? _lastPopulationKey;
    private bool _disposed;

    public WildlifeController()
    {
        _birdMaterial = WildlifeShaderFactory.CreateSoaringBirdMaterial();
        _wildlifeMaterial = WildlifeShaderFactory.CreateWildlifeMaterial();
        _microCritterMaterial = WildlifeShaderFactory.CreateMicroCritterMaterial();

        foreach (WildlifeSpecies species in Enum.GetValues<WildlifeSpecies>())
        {
            if (TryGetSculptedWildlifeMesh(species, out ArrayMesh glbMesh))
            {
                _speciesMeshes[species] = glbMesh;
                _libraryOwnedSpecies.Add(species);
            }
            else
            {
                _speciesMeshes[species] = BuildSpeciesMesh(species);
            }
        }
    }

    public void PopulatePlanetWildlife(
        Node3D root,
        PlanetTurnSession session,
        PlanetMap planetMap,
        ContinuousTerrainField? terrainField,
        BorderGrid borderGrid,
        PlanetBodyKind bodyKind,
        int wrapMarginCols,
        Func<int, int, VisibilityState> visibilityResolver,
        Func<TerrainKind, float> fallbackHeightResolver,
        IReadOnlySet<HexCoord> occupiedCoords,
        bool isSymbolic2DMode = false)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(borderGrid);
        ArgumentNullException.ThrowIfNull(visibilityResolver);
        ArgumentNullException.ThrowIfNull(fallbackHeightResolver);
        ArgumentNullException.ThrowIfNull(occupiedCoords);

        // Strictly terrestrial living planets only; never Moon, Mars, or barren worlds.
        if (_disposed || bodyKind != PlanetBodyKind.Terrestrial)
        {
            _activeWildlifeRoot = null;
            _lastPopulationKey = null;
            _rootCacheKeys.Remove(root);
            if (root.GetChildCount() > 0)
            {
                ClearChildren(root);
            }
            return;
        }

        _activeWildlifeRoot = root;
        if (isSymbolic2DMode)
        {
            return;
        }

        bool isAncientEra = !session.HasSpaceEraUnlocked();
        ulong visHash = ComputeVisibilityAndOccupancyHash(session, borderGrid, visibilityResolver, occupiedCoords);
        string cacheKey = string.Create(
            CultureInfo.InvariantCulture,
            $"{planetMap.Seed.Value}:{session.Dimensions.Width}x{session.Dimensions.Height}:{isAncientEra}:{wrapMarginCols}:{visHash}");
        if ((string.Equals(_lastPopulationKey, cacheKey, StringComparison.Ordinal) ||
             (_rootCacheKeys.TryGetValue(root, out string? rootKey) && string.Equals(rootKey, cacheKey, StringComparison.Ordinal))) &&
            root.GetChildCount() > 0)
        {
            _lastPopulationKey = cacheKey;
            return;
        }

        _lastPopulationKey = cacheKey;
        _rootCacheKeys[root] = cacheKey;
        ClearChildren(root);

        var instancesBySpecies = new Dictionary<WildlifeSpecies, List<(Transform3D Transform, Color Custom)>>();
        foreach (WildlifeSpecies species in Enum.GetValues<WildlifeSpecies>())
        {
            instancesBySpecies[species] = [];
        }

        HexMapDimensions dims = session.Dimensions;
        int heightMinusOne = Math.Max(1, dims.Height - 1);
        var oasisCoords = CollectOasisCoords(session, dims);

        for (int row = 0; row < dims.Height; row++)
        {
            float absLat = MathF.Abs(((row / (float)heightMinusOne) * 2.0f) - 1.0f);

            for (int col = -wrapMarginCols; col < dims.Width + wrapMarginCols; col++)
            {
                int canonicalCol = dims.WrapsEastWest ? dims.WrapOffsetColumn(col) : col;
                if (visibilityResolver(canonicalCol, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, WorldMapSceneBuilder.PlanetHexRadius);
                uint hash = HashCoords(canonicalCol, row);

                // Soaring birds glide at cloud height over temperate/tropical land & coastal skies.
                TerrainKind terrain = session.GetTerrain(canonicalCol, row);
                if (terrain is not (TerrainKind.Snow or TerrainKind.Glacier or TerrainKind.Volcano) &&
                    (hash % 23U) == 0U &&
                    absLat < 0.78f)
                {
                    AddSoaringBirdFlock(instancesBySpecies[WildlifeSpecies.SoaringBird], center, hash);
                }

                if (terrain.IsWaterTerrain() ||
                    terrain == TerrainKind.Volcano ||
                    occupiedCoords.Contains(canonicalCoord) ||
                    borderGrid.GetTile(canonicalCol, row).IsBorderTile ||
                    session.GetTileImprovement(canonicalCol, row) != TileImprovementKind.None ||
                    session.GetResourceDeposit(canonicalCol, row) is not null)
                {
                    continue;
                }

                bool hasCoastalNeighbor = HasCoastalWaterNeighbor(session, dims, canonicalCoord);
                bool hasNearbyOasis = HasNearbyOasis(dims, oasisCoords, canonicalCoord, maxDistance: 3);
                TryPopulateTileWildlife(
                    instancesBySpecies,
                    terrain,
                    absLat,
                    isAncientEra,
                    hasCoastalNeighbor,
                    hasNearbyOasis,
                    center,
                    terrainField,
                    fallbackHeightResolver,
                    hash);
            }
        }

        foreach ((WildlifeSpecies species, List<(Transform3D Transform, Color Custom)> entries) in instancesBySpecies)
        {
            if (entries.Count == 0 || !_speciesMeshes.TryGetValue(species, out ArrayMesh? mesh))
            {
                continue;
            }

            bool isBird = species == WildlifeSpecies.SoaringBird;
            bool isMicroCritter = IsMicroCritterSpecies(species);
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = true,
                Mesh = mesh,
                InstanceCount = entries.Count,
            };

            var minBounds = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var maxBounds = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < entries.Count; i++)
            {
                mm.SetInstanceTransform(i, entries[i].Transform);
                mm.SetInstanceCustomData(i, entries[i].Custom);
                Vector3 origin = entries[i].Transform.Origin;
                minBounds = new Vector3(MathF.Min(minBounds.X, origin.X), MathF.Min(minBounds.Y, origin.Y), MathF.Min(minBounds.Z, origin.Z));
                maxBounds = new Vector3(MathF.Max(maxBounds.X, origin.X), MathF.Max(maxBounds.Y, origin.Y), MathF.Max(maxBounds.Z, origin.Z));
            }

            float padXZ = isBird ? 0.85f : (isMicroCritter ? 0.55f : 0.35f);
            float padY = isBird ? 0.55f : 0.35f;
            var aabbPos = minBounds - new Vector3(padXZ, padY, padXZ);
            var aabbSize = (maxBounds - minBounds) + new Vector3(padXZ * 2.0f, padY * 2.0f, padXZ * 2.0f);

            var node = new MultiMeshInstance3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"Wildlife_{species}"),
                Multimesh = mm,
                MaterialOverride = isBird
                    ? _birdMaterial
                    : isMicroCritter
                        ? _microCritterMaterial
                        : _wildlifeMaterial,
                CustomAabb = new Aabb(aabbPos, aabbSize),
                CastShadow = isBird
                    ? GeometryInstance3D.ShadowCastingSetting.On
                    : GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = !isMicroCritter || (_lastMicroVisible ?? true),
            };
            root.AddChild(node);
        }

        _lastLodRoot = null;
    }

    /// <summary>
    /// Smoothly fades and culls tiny animated micro-critters (desert scorpions/spiders, jungle monkeys/snakes)
    /// when zoomed out beyond close/medium tactical view so strategic altitude incurs zero overhead.
    /// </summary>
    public void UpdateZoomLod(MapScale activeScale, float orthoSize, bool isSymbolic2DMode)
    {
        if (_disposed || _activeWildlifeRoot is null || !GodotObject.IsInstanceValid(_activeWildlifeRoot))
        {
            return;
        }

        const float fullVisibleOrtho = 17.0f;
        const float cullOrtho = 22.5f;
        bool shouldShow = activeScale == MapScale.Planet && !isSymbolic2DMode && orthoSize < cullOrtho;
        float targetScale = shouldShow
            ? Math.Clamp((cullOrtho - orthoSize) / (cullOrtho - fullVisibleOrtho), 0.0f, 1.0f)
            : 0.0f;

        bool becameVisible = shouldShow && (_lastMicroVisible != true);
        bool hitEndpoint =
            (targetScale <= 0.0f && _lastMicroZoomScale > 0.0f) ||
            (targetScale >= 1.0f && _lastMicroZoomScale < 1.0f);
        if (becameVisible || _lastMicroZoomScale < 0.0f || hitEndpoint || MathF.Abs(targetScale - _lastMicroZoomScale) > 0.01f)
        {
            _lastMicroZoomScale = targetScale;
            _microCritterMaterial.SetShaderParameter("zoom_scale", targetScale);
        }

        if (_lastMicroVisible == shouldShow && ReferenceEquals(_lastLodRoot, _activeWildlifeRoot))
        {
            return;
        }

        _lastMicroVisible = shouldShow;
        _lastLodRoot = _activeWildlifeRoot;
        foreach (Node child in _activeWildlifeRoot.GetChildren())
        {
            if (child is MultiMeshInstance3D mm &&
                (mm.Name == "Wildlife_Scorpion" ||
                 mm.Name == "Wildlife_DesertSpider" ||
                 mm.Name == "Wildlife_JungleMonkey" ||
                 mm.Name == "Wildlife_JungleSnake"))
            {
                mm.Visible = shouldShow;
            }
        }
    }

    public void InvalidateCache()
    {
        _lastPopulationKey = null;
        _lastLodRoot = null;
        _rootCacheKeys.Clear();
    }

    public void SetActiveRoot(Node3D? root)
    {
        _activeWildlifeRoot = root;
    }

    public void InvalidateRoot(Node3D? root)
    {
        if (root is not null)
        {
            _rootCacheKeys.Remove(root);
            if (ReferenceEquals(_activeWildlifeRoot, root))
            {
                _activeWildlifeRoot = null;
                _lastLodRoot = null;
            }
        }
    }

    private static ulong ComputeVisibilityAndOccupancyHash(
        PlanetTurnSession session,
        BorderGrid borderGrid,
        Func<int, int, VisibilityState> visibilityResolver,
        IReadOnlySet<HexCoord> occupiedCoords)
    {
        HexMapDimensions dims = session.Dimensions;
        ulong hash = 14695981039346656037UL;
        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                VisibilityState vis = visibilityResolver(col, row);
                hash ^= (ulong)(byte)vis;
                hash *= 1099511628211UL;
                TileBorderState border = borderGrid.GetTile(col, row);
                hash ^= border.IsBorderTile ? 1UL : 0UL;
                hash *= 1099511628211UL;
                hash ^= (ulong)(byte)session.GetTileImprovement(col, row);
                hash *= 1099511628211UL;
                hash ^= session.GetResourceDeposit(col, row).HasValue ? 1UL : 0UL;
                hash *= 1099511628211UL;
            }
        }

        ulong coordXor = 0UL;
        ulong coordSum = 0UL;
        foreach (HexCoord coord in occupiedCoords)
        {
            ulong itemHash = (unchecked((ulong)(uint)coord.Q) * 0x9E37_79B9_7F4A_7C15UL) ^
                             (unchecked((ulong)(uint)coord.R) * 0xBF58_476D_1CE4_E5B9UL);
            coordXor ^= itemHash;
            coordSum = unchecked(coordSum + itemHash);
        }

        hash ^= coordXor ^ (coordSum * 0x94D0_49BB_1331_11EBUL);
        hash ^= (ulong)occupiedCoords.Count * 0x9E37_79B9_7F4A_7C15UL;
        return hash;
    }

    private static List<HexCoord> CollectOasisCoords(PlanetTurnSession session, HexMapDimensions dims)
    {
        var list = new List<HexCoord>();
        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                if (session.GetTerrain(col, row) == TerrainKind.Oasis)
                {
                    list.Add(HexCoord.FromOffset(col, row));
                }
            }
        }

        return list;
    }

    private static bool HasNearbyOasis(
        HexMapDimensions dims,
        List<HexCoord> oasisCoords,
        HexCoord coord,
        int maxDistance)
    {
        foreach (HexCoord oasis in oasisCoords)
        {
            int dist = coord.DistanceTo(oasis);
            if (dims.WrapsEastWest)
            {
                (int oCol, int oRow) = oasis.ToOffset();
                dist = Math.Min(dist, coord.DistanceTo(HexCoord.FromOffset(oCol + dims.Width, oRow)));
                dist = Math.Min(dist, coord.DistanceTo(HexCoord.FromOffset(oCol - dims.Width, oRow)));
            }

            if (dist <= maxDistance)
            {
                return true;
            }
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach ((WildlifeSpecies species, ArrayMesh mesh) in _speciesMeshes)
        {
            if (!_libraryOwnedSpecies.Contains(species))
            {
                mesh.Dispose();
            }
        }

        _speciesMeshes.Clear();
        _libraryOwnedSpecies.Clear();
        _birdMaterial.Dispose();
        _wildlifeMaterial.Dispose();
        _microCritterMaterial.Dispose();
    }

    private static void AddSoaringBirdFlock(
        List<(Transform3D Transform, Color Custom)> list,
        Vector3 center,
        uint hash)
    {
        int flockSize = 3 + (int)(hash % 3U);
        float baseAltitude = 2.25f + (((hash >> 4) & 0x1F) / 31.0f * 0.58f);
        float heading = ((hash >> 9) & 0xFF) / 256.0f * MathF.Tau;
        float cosH = MathF.Cos(heading);
        float sinH = MathF.Sin(heading);

        for (int i = 0; i < flockSize; i++)
        {
            float vSide = i == 0 ? 0.0f : ((i & 1) == 1 ? -1.0f : 1.0f) * ((i + 1) / 2) * 0.17f;
            float vBack = i == 0 ? 0.0f : ((i + 1) / 2) * 0.16f;
            float localX = (vSide * cosH) - (vBack * sinH);
            float localZ = (vSide * sinH) + (vBack * cosH);
            float altJitter = ((i * 37) % 10) * 0.012f;

            Vector3 pos = new(center.X + localX, baseAltitude + altJitter, center.Z + localZ);
            float scale = 0.85f + (((hash >> (12 + i)) & 0x7) / 7.0f * 0.28f);
            Basis basis = Basis.FromEuler(new Vector3(0.0f, -heading + MathF.PI * 0.5f, 0.0f)).Scaled(Vector3.One * scale);

            float phase = (((hash >> 3) + (uint)(i * 97)) % 100U) * 0.0628f;
            float flapSpeed = 5.4f + (i * 0.45f);
            float glideAmp = 0.032f;
            float tint = 0.90f + ((i & 1) * 0.10f);
            list.Add((new Transform3D(basis, pos), new Color(phase, flapSpeed, glideAmp, tint)));
        }
    }

    private static void TryPopulateTileWildlife(
        Dictionary<WildlifeSpecies, List<(Transform3D Transform, Color Custom)>> instancesBySpecies,
        TerrainKind terrain,
        float absLat,
        bool isAncientEra,
        bool hasCoastalNeighbor,
        bool hasNearbyOasis,
        Vector3 center,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        uint hash)
    {
        uint roll = (hash >> 5) % 100U;

        // Stone Age / Ancient iconic megafauna (only before the Space Era).
        if (isAncientEra)
        {
            if ((terrain is TerrainKind.Tundra or TerrainKind.Snow ||
                 (terrain is TerrainKind.Plains or TerrainKind.Grassland && absLat >= 0.54f)) &&
                roll < 12U)
            {
                AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Mammoth], center, terrain, terrainField, fallbackHeightResolver, hash, count: 1 + (int)(roll & 1U), spread: 0.24f, minScale: 0.92f, maxScale: 1.12f, speed: 1.1f, amp: 0.014f);
                return;
            }

            if ((terrain is TerrainKind.Hills ||
                 ((terrain is TerrainKind.Forest or TerrainKind.Plains) && absLat <= 0.52f)) &&
                roll >= 12U && roll < 20U)
            {
                AddAnimalGroup(instancesBySpecies[WildlifeSpecies.SabertoothTiger], center, terrain, terrainField, fallbackHeightResolver, hash, count: 1, spread: 0.18f, minScale: 0.94f, maxScale: 1.10f, speed: 1.6f, amp: 0.016f);
                return;
            }
        }

        switch (terrain)
        {
            case TerrainKind.Snow:
            case TerrainKind.Glacier:
                if (hasCoastalNeighbor && roll < 22U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Penguin], center, terrain, terrainField, fallbackHeightResolver, hash, count: 3, spread: 0.22f, minScale: 0.88f, maxScale: 1.08f, speed: 2.3f, amp: 0.012f);
                }
                else if (roll >= 22U && roll < 31U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.PolarBear], center, terrain, terrainField, fallbackHeightResolver, hash, count: 1, spread: 0.18f, minScale: 0.95f, maxScale: 1.10f, speed: 1.2f, amp: 0.013f);
                }
                break;

            case TerrainKind.Tundra:
                if (roll >= 14U && roll < 26U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Reindeer], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2 + (int)(roll & 1U), spread: 0.25f, minScale: 0.88f, maxScale: 1.06f, speed: 1.5f, amp: 0.012f);
                }
                else if (roll >= 26U && roll < 34U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Deer], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2, spread: 0.24f, minScale: 0.88f, maxScale: 1.06f, speed: 1.5f, amp: 0.012f);
                }
                break;

            case TerrainKind.Oasis:
                if (roll < 36U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Camel], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2, spread: 0.22f, minScale: 0.90f, maxScale: 1.06f, speed: 1.4f, amp: 0.013f);
                }
                break;

            case TerrainKind.Desert:
            case TerrainKind.DesertDunes:
                if (roll < 15U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Scorpion], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2, spread: 0.24f, minScale: 0.92f, maxScale: 1.18f, speed: 2.3f, amp: 0.012f, customMode: 0.0f);
                }
                else if (roll >= 15U && roll < 30U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.DesertSpider], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2, spread: 0.26f, minScale: 0.92f, maxScale: 1.20f, speed: 2.8f, amp: 0.012f, customMode: 0.0f);
                }
                else if (hasNearbyOasis && roll >= 30U && roll < 40U && absLat <= 0.48f)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Camel], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2, spread: 0.24f, minScale: 0.90f, maxScale: 1.06f, speed: 1.4f, amp: 0.013f);
                }
                break;

            case TerrainKind.Jungle:
                if (roll < 16U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.JungleMonkey], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2, spread: 0.25f, minScale: 0.94f, maxScale: 1.18f, speed: 2.4f, amp: 0.014f, customMode: 0.5f, verticalOffset: 0.14f);
                }
                else if (roll >= 16U && roll < 32U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.JungleSnake], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2, spread: 0.26f, minScale: 0.96f, maxScale: 1.24f, speed: 2.2f, amp: 0.010f, customMode: 1.0f);
                }
                break;

            case TerrainKind.Plains:
                if (absLat <= 0.44f)
                {
                    if (roll < 8U)
                    {
                        AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Lion], center, terrain, terrainField, fallbackHeightResolver, hash, count: 1 + (int)(roll & 1U), spread: 0.20f, minScale: 0.92f, maxScale: 1.08f, speed: 1.4f, amp: 0.014f);
                    }
                    else if (roll >= 8U && roll < 16U)
                    {
                        AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Elephant], center, terrain, terrainField, fallbackHeightResolver, hash, count: 1 + (int)(roll & 1U), spread: 0.24f, minScale: 0.90f, maxScale: 1.08f, speed: 1.1f, amp: 0.013f);
                    }
                    else if (roll >= 16U && roll < 28U)
                    {
                        AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Gazelle], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2 + (int)(roll & 1U), spread: 0.26f, minScale: 0.88f, maxScale: 1.04f, speed: 1.8f, amp: 0.013f);
                    }
                }
                else if (roll < 12U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Deer], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2, spread: 0.24f, minScale: 0.88f, maxScale: 1.04f, speed: 1.5f, amp: 0.012f);
                }
                break;

            case TerrainKind.Grassland:
            case TerrainKind.Forest:
                if (absLat >= 0.56f && roll >= 18U && roll < 28U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Reindeer], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2 + (int)(roll & 1U), spread: 0.25f, minScale: 0.88f, maxScale: 1.05f, speed: 1.5f, amp: 0.012f);
                }
                else if (roll >= 20U && roll < 31U)
                {
                    AddAnimalGroup(instancesBySpecies[WildlifeSpecies.Deer], center, terrain, terrainField, fallbackHeightResolver, hash, count: 2 + (int)(roll & 1U), spread: 0.25f, minScale: 0.88f, maxScale: 1.05f, speed: 1.5f, amp: 0.012f);
                }
                break;
        }
    }

    private static void AddAnimalGroup(
        List<(Transform3D Transform, Color Custom)> list,
        Vector3 tileCenter,
        TerrainKind terrain,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        uint hash,
        int count,
        float spread,
        float minScale,
        float maxScale,
        float speed,
        float amp,
        float customMode = 1.0f,
        float verticalOffset = 0.0f)
    {
        for (int i = 0; i < count; i++)
        {
            uint subHash = HashCoords((int)(hash & 0xFFFF), i + 17);
            float angle = ((subHash & 0xFF) / 256.0f) * MathF.Tau;
            float dist = count == 1 ? 0.14f : spread * (0.45f + (((subHash >> 8) & 0x1F) / 31.0f * 0.55f));
            float px = tileCenter.X + (MathF.Cos(angle) * dist);
            float pz = tileCenter.Z + (MathF.Sin(angle) * dist);
            float py = (terrainField is not null
                ? terrainField.SampleSurfaceHeight(px, pz)
                : fallbackHeightResolver(terrain)) + verticalOffset;

            float yaw = ((subHash >> 13) & 0xFF) / 256.0f * MathF.Tau;
            float scale = minScale + (((subHash >> 21) & 0x1F) / 31.0f * (maxScale - minScale));
            Basis basis = Basis.FromEuler(new Vector3(0.0f, yaw, 0.0f)).Scaled(Vector3.One * scale);

            float phase = ((subHash & 0x7F) / 128.0f) * MathF.Tau;
            list.Add((new Transform3D(basis, new Vector3(px, py, pz)), new Color(phase, speed, amp, customMode)));
        }
    }

    private static bool IsMicroCritterSpecies(WildlifeSpecies species) =>
        species is WildlifeSpecies.Scorpion or
            WildlifeSpecies.DesertSpider or
            WildlifeSpecies.JungleMonkey or
            WildlifeSpecies.JungleSnake;

    private static bool HasCoastalWaterNeighbor(PlanetTurnSession session, HexMapDimensions dims, HexCoord coord)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dims.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
            {
                (int nCol, int nRow) = neighbor.ToOffset();
                if (session.GetTerrain(nCol, nRow).IsWaterTerrain())
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static uint HashCoords(int a, int b)
    {
        unchecked
        {
            uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x9E3779B9U;
            h ^= h >> 16;
            h *= 0x85EBCA6BU;
            h ^= h >> 13;
            h *= 0xC2B2AE35U;
            h ^= h >> 16;
            return h;
        }
    }

    private static void ClearChildren(Node3D root)
    {
        foreach (Node child in root.GetChildren())
        {
            root.RemoveChild(child);
            child.QueueFree();
        }
    }
}
