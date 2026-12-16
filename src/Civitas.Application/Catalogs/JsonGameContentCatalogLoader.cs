using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using Civitas.Application.Localization;
using Civitas.Core.Catalogs;

namespace Civitas.Application.Catalogs;

/// <summary>
/// Loads, merges, validates, and serializes data-driven <see cref="GameContentCatalog"/> registries
/// from JSON files (<c>biomes.json</c>, <c>units.json</c>, <c>sites.json</c>, <c>techs.json</c>, <c>planets.json</c>)
/// with strict path containment and fail-closed validation.
/// </summary>
public sealed partial class JsonGameContentCatalogLoader
{
    public const string BiomesFileName = "biomes.json";
    public const string UnitsFileName = "units.json";
    public const string SitesFileName = "sites.json";
    public const string TechsFileName = "techs.json";
    public const string PlanetsFileName = "planets.json";
    public const string CityBuildingsFileName = "city-buildings.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
    };

    private static readonly ConcurrentDictionary<string, AsyncDirectoryGate> DirectoryGates =
        new(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);

    private readonly string? _allowedRootDirectory;

    /// <summary>
    /// Initializes a new <see cref="JsonGameContentCatalogLoader"/>, optionally constrained to
    /// <paramref name="allowedRootDirectory"/> for strict path containment.
    /// </summary>
    public JsonGameContentCatalogLoader(string? allowedRootDirectory = null)
    {
        if (allowedRootDirectory is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(allowedRootDirectory);
            EnsureNoTraversalSegments(allowedRootDirectory, nameof(allowedRootDirectory));
            _allowedRootDirectory = NormalizeTrimmedPath(Path.GetFullPath(allowedRootDirectory));
        }
    }

    /// <summary>
    /// Loads a validated <see cref="GameContentCatalog"/> from <paramref name="catalogDirectory"/>.
    /// </summary>
    public GameContentCatalog Load(
        string catalogDirectory,
        CatalogLoadMode mode = CatalogLoadMode.MergeWithDefaults)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "CatalogLoadMode must be a defined enum value.");
        }

        string fullDirectory = ResolveSafeCatalogDirectory(catalogDirectory, nameof(catalogDirectory));
        AsyncDirectoryGate gate = GetDirectoryGate(fullDirectory);
        gate.Enter();
        try
        {
            ValidateResolvedCatalogDirectory(fullDirectory, nameof(catalogDirectory), _allowedRootDirectory);
            return LoadCore(fullDirectory, mode);
        }
        finally
        {
            gate.Exit();
        }
    }

    /// <summary>
    /// Loads a validated <see cref="GameContentCatalog"/> from a relative <paramref name="relativeCatalogDirectory"/>
    /// strictly contained inside <paramref name="rootDirectory"/>.
    /// </summary>
    public GameContentCatalog LoadFromSubdirectory(
        string rootDirectory,
        string relativeCatalogDirectory,
        CatalogLoadMode mode = CatalogLoadMode.MergeWithDefaults)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "CatalogLoadMode must be a defined enum value.");
        }

        string fullDirectory = ResolveSafeSubdirectoryCatalogDirectory(
            rootDirectory,
            relativeCatalogDirectory,
            nameof(rootDirectory),
            nameof(relativeCatalogDirectory),
            out string fullRoot);

        AsyncDirectoryGate gate = GetDirectoryGate(fullDirectory);
        gate.Enter();
        try
        {
            ValidateResolvedSubdirectoryCatalogDirectory(fullRoot, fullDirectory, nameof(relativeCatalogDirectory));
            return LoadCore(fullDirectory, mode);
        }
        finally
        {
            gate.Exit();
        }
    }

    /// <summary>
    /// Asynchronously loads a validated <see cref="GameContentCatalog"/> from <paramref name="catalogDirectory"/>.
    /// </summary>
    public async Task<GameContentCatalog> LoadAsync(
        string catalogDirectory,
        CatalogLoadMode mode = CatalogLoadMode.MergeWithDefaults,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "CatalogLoadMode must be a defined enum value.");
        }

        string fullDirectory = ResolveSafeCatalogDirectory(catalogDirectory, nameof(catalogDirectory));
        AsyncDirectoryGate gate = GetDirectoryGate(fullDirectory);
        await gate.EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ValidateResolvedCatalogDirectory(fullDirectory, nameof(catalogDirectory), _allowedRootDirectory);
            return await LoadCoreAsync(fullDirectory, mode, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Exit();
        }
    }

    /// <summary>
    /// Serializes <paramref name="catalog"/> to the five canonical JSON files inside <paramref name="catalogDirectory"/>.
    /// </summary>
    public void Save(IGameContentCatalog catalog, string catalogDirectory) =>
        Save(catalog, catalogDirectory, beforeCommitFile: null);

    internal void Save(
        IGameContentCatalog catalog,
        string catalogDirectory,
        Action<string>? beforeCommitFile)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        GameContentCatalogValidator.ValidateAndThrow(catalog);

        string fullDirectory = ResolveSafeCatalogDirectory(catalogDirectory, nameof(catalogDirectory));
        AsyncDirectoryGate gate = GetDirectoryGate(fullDirectory);
        gate.Enter();
        try
        {
            ValidateResolvedCatalogDirectory(fullDirectory, nameof(catalogDirectory), _allowedRootDirectory);
            Directory.CreateDirectory(fullDirectory);

            (string TempPath, string DestPath)[] staged = new (string, string)[6];
            (string Path, FileAttributes OriginalAttributes)?[] backups = new (string, FileAttributes)?[staged.Length];
            int committedCount = 0;
            bool succeeded = false;
            try
            {
                staged[0] = StageJsonArray(ResolveSafeFilePath(fullDirectory, BiomesFileName), MapBiomesToDtos(catalog.Biomes));
                staged[1] = StageJsonArray(ResolveSafeFilePath(fullDirectory, UnitsFileName), MapUnitsToDtos(catalog.Units));
                staged[2] = StageJsonArray(ResolveSafeFilePath(fullDirectory, SitesFileName), MapSitesToDtos(catalog.Sites));
                staged[3] = StageJsonArray(ResolveSafeFilePath(fullDirectory, TechsFileName), MapTechsToDtos(catalog.Techs));
                staged[4] = StageJsonArray(ResolveSafeFilePath(fullDirectory, PlanetsFileName), MapPlanetsToDtos(catalog.PlanetArchetypes));
                staged[5] = StageJsonArray(ResolveSafeFilePath(fullDirectory, CityBuildingsFileName), MapCityBuildingsToDtos(catalog.CityBuildings));

                for (int i = 0; i < staged.Length; i++)
                {
                    (string tempPath, string destPath) = staged[i];
                    if (File.Exists(destPath))
                    {
                        FileAttributes origAttrs = File.GetAttributes(destPath);
                        string backupPath = Path.Combine(
                            fullDirectory,
                            $".{Path.GetFileName(destPath)}.{Guid.NewGuid():N}.bak");
                        backups[i] = (backupPath, origAttrs);
                        File.Copy(destPath, backupPath, overwrite: true);
                        FileAttributes backupAttrs = File.GetAttributes(backupPath);
                        if ((backupAttrs & FileAttributes.ReadOnly) != 0)
                        {
                            File.SetAttributes(backupPath, backupAttrs & ~FileAttributes.ReadOnly);
                        }
                    }

                    beforeCommitFile?.Invoke(destPath);
                    File.Move(tempPath, destPath, overwrite: true);
                    committedCount = i + 1;
                }

                succeeded = true;
            }
            catch (Exception ex)
            {
                List<Exception>? rollbackErrors = null;
                for (int i = committedCount - 1; i >= 0; i--)
                {
                    try
                    {
                        string destPath = staged[i].DestPath;
                        if (backups[i] is { } backup && !string.IsNullOrEmpty(backup.Path) && File.Exists(backup.Path))
                        {
                            File.Move(backup.Path, destPath, overwrite: true);
                            if ((backup.OriginalAttributes & FileAttributes.ReadOnly) != 0)
                            {
                                File.SetAttributes(destPath, backup.OriginalAttributes);
                            }
                        }
                        else if (File.Exists(destPath))
                        {
                            File.Delete(destPath);
                        }
                    }
                    catch (Exception rollbackEx) when (rollbackEx is IOException or UnauthorizedAccessException)
                    {
                        (rollbackErrors ??= []).Add(rollbackEx);
                    }
                }

                if (rollbackErrors is not null)
                {
                    throw new AggregateException("Catalog save failed and rollback encountered errors.", [ex, .. rollbackErrors]);
                }

                foreach ((string Path, FileAttributes OriginalAttributes)? backup in backups)
                {
                    TryDeleteBestEffort(backup?.Path);
                }

                throw;
            }
            finally
            {
                foreach ((string tempPath, _) in staged)
                {
                    TryDeleteBestEffort(tempPath);
                }

                if (succeeded)
                {
                    foreach ((string Path, FileAttributes OriginalAttributes)? backup in backups)
                    {
                        TryDeleteBestEffort(backup?.Path);
                    }
                }
            }
        }
        finally
        {
            gate.Exit();
        }
    }

    private static AsyncDirectoryGate GetDirectoryGate(string fullDirectory) =>
        DirectoryGates.GetOrAdd(ResolveCanonicalLockDirectory(fullDirectory), static _ => new AsyncDirectoryGate());

    /// <summary>
    /// Loads optional <c>localization.en-US.json</c> and <c>localization.de-DE.json</c> override dictionaries
    /// from <paramref name="catalogDirectory"/> with the same path containment and validation rules.
    /// </summary>
    public IReadOnlyDictionary<CivitasLanguage, IReadOnlyDictionary<string, string>> LoadLocalizationOverrides(
        string catalogDirectory)
    {
        string fullDirectory = ResolveSafeCatalogDirectory(catalogDirectory, nameof(catalogDirectory));
        AsyncDirectoryGate gate = GetDirectoryGate(fullDirectory);
        gate.Enter();
        try
        {
            ValidateResolvedCatalogDirectory(fullDirectory, nameof(catalogDirectory), _allowedRootDirectory);
            var result = new Dictionary<CivitasLanguage, IReadOnlyDictionary<string, string>>();
            var errors = new List<string>();
            if (!TryProbeDirectoryExists(fullDirectory, errors))
            {
                if (errors.Count > 0)
                {
                    throw new GameContentCatalogValidationException(errors);
                }

                return result;
            }

            foreach (CivitasLanguage language in new[] { CivitasLanguage.English, CivitasLanguage.German })
            {
                string fileName = $"localization.{language.ToCultureCode()}.json";
                string filePath = ResolveSafeFilePath(fullDirectory, fileName);
                if (!TryProbeFileExists(filePath, fileName, "Localization", errors))
                {
                    continue;
                }

                try
                {
                    string json = File.ReadAllText(filePath);
                    Dictionary<string, string?>? parsed = JsonSerializer.Deserialize<Dictionary<string, string?>>(json, SerializerOptions);
                    if (parsed is null)
                    {
                        errors.Add($"Localization override file '{fileName}' must contain a JSON object.");
                        continue;
                    }

                    var validated = new Dictionary<string, string>(parsed.Count, StringComparer.Ordinal);
                    bool fileValid = true;
                    foreach (KeyValuePair<string, string?> kvp in parsed)
                    {
                        if (string.IsNullOrWhiteSpace(kvp.Key))
                        {
                            errors.Add($"Localization override '{fileName}' contains an empty or whitespace key.");
                            fileValid = false;
                            continue;
                        }

                        if (string.IsNullOrWhiteSpace(kvp.Value))
                        {
                            errors.Add($"Localization override '{fileName}' has null or whitespace value for key '{kvp.Key}'.");
                            fileValid = false;
                            continue;
                        }

                        validated[kvp.Key] = kvp.Value;
                    }

                    if (fileValid)
                    {
                        result[language] = validated;
                    }
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
                {
                    errors.Add($"Failed to load localization override '{fileName}': {ex.Message}");
                }
            }

            if (errors.Count > 0)
            {
                throw new GameContentCatalogValidationException(errors);
            }

            return result;
        }
        finally
        {
            gate.Exit();
        }
    }

    private GameContentCatalog LoadCore(string fullDirectory, CatalogLoadMode mode)
    {
        var errors = new List<string>();
        if (!TryProbeDirectoryExists(fullDirectory, errors))
        {
            if (errors.Count > 0)
            {
                throw new GameContentCatalogValidationException(errors);
            }

            if (mode == CatalogLoadMode.MergeWithDefaults)
            {
                return GameContentCatalog.CreateDefault();
            }

            errors.Add($"Catalog directory '{fullDirectory}' does not exist.");
            throw new GameContentCatalogValidationException(errors);
        }

        IReadOnlyList<BiomeDefinition> biomes = LoadCategory(
            fullDirectory, BiomesFileName, mode, "Biome",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.Biomes : [],
            b => b.Id,
            (json, existingById) => ParseArray<BiomeCatalogDto, BiomeDefinition>(json, BiomesFileName, "Biome", existingById, d => d.Id, MapBiomeDto, errors),
            errors);

        IReadOnlyList<UnitDefinition> units = LoadCategory(
            fullDirectory, UnitsFileName, mode, "Unit",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.Units : [],
            u => u.Id,
            (json, existingById) => ParseArray<UnitCatalogDto, UnitDefinition>(json, UnitsFileName, "Unit", existingById, d => d.Id, MapUnitDto, errors),
            errors);

        IReadOnlyList<SiteDefinition> sites = LoadCategory(
            fullDirectory, SitesFileName, mode, "Site",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.Sites : [],
            s => s.Id,
            (json, existingById) => ParseArray<SiteCatalogDto, SiteDefinition>(json, SitesFileName, "Site", existingById, d => d.Id, MapSiteDto, errors),
            errors);

        IReadOnlyList<TechDefinition> techs = LoadCategory(
            fullDirectory, TechsFileName, mode, "Tech",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.Techs : [],
            t => t.Id,
            (json, existingById) => ParseArray<TechCatalogDto, TechDefinition>(json, TechsFileName, "Tech", existingById, d => d.Id, MapTechDto, errors),
            errors);

        IReadOnlyList<PlanetArchetypeDefinition> planets = LoadCategory(
            fullDirectory, PlanetsFileName, mode, "PlanetArchetype",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.PlanetArchetypes : [],
            p => p.Id,
            (json, existingById) => ParseArray<PlanetArchetypeCatalogDto, PlanetArchetypeDefinition>(json, PlanetsFileName, "PlanetArchetype", existingById, d => d.Id, MapPlanetDto, errors),
            errors);

        IReadOnlyList<CityBuildingDefinition> cityBuildings = LoadCategory(
            fullDirectory, CityBuildingsFileName, mode, "CityBuilding",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.CityBuildings : [],
            b => b.Id,
            (json, existingById) => ParseArray<CityBuildingCatalogDto, CityBuildingDefinition>(json, CityBuildingsFileName, "CityBuilding", existingById, d => d.Id, MapCityBuildingDto, errors),
            errors);

        return FinalizeAndValidate(biomes, units, sites, techs, planets, cityBuildings, errors);
    }

    private async Task<GameContentCatalog> LoadCoreAsync(
        string fullDirectory,
        CatalogLoadMode mode,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        if (!TryProbeDirectoryExists(fullDirectory, errors))
        {
            if (errors.Count > 0)
            {
                throw new GameContentCatalogValidationException(errors);
            }

            if (mode == CatalogLoadMode.MergeWithDefaults)
            {
                return GameContentCatalog.CreateDefault();
            }

            errors.Add($"Catalog directory '{fullDirectory}' does not exist.");
            throw new GameContentCatalogValidationException(errors);
        }

        IReadOnlyList<BiomeDefinition> biomes = await LoadCategoryAsync(
            fullDirectory, BiomesFileName, mode, "Biome",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.Biomes : [],
            b => b.Id,
            (json, existingById) => ParseArray<BiomeCatalogDto, BiomeDefinition>(json, BiomesFileName, "Biome", existingById, d => d.Id, MapBiomeDto, errors),
            errors,
            cancellationToken).ConfigureAwait(false);

        IReadOnlyList<UnitDefinition> units = await LoadCategoryAsync(
            fullDirectory, UnitsFileName, mode, "Unit",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.Units : [],
            u => u.Id,
            (json, existingById) => ParseArray<UnitCatalogDto, UnitDefinition>(json, UnitsFileName, "Unit", existingById, d => d.Id, MapUnitDto, errors),
            errors,
            cancellationToken).ConfigureAwait(false);

        IReadOnlyList<SiteDefinition> sites = await LoadCategoryAsync(
            fullDirectory, SitesFileName, mode, "Site",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.Sites : [],
            s => s.Id,
            (json, existingById) => ParseArray<SiteCatalogDto, SiteDefinition>(json, SitesFileName, "Site", existingById, d => d.Id, MapSiteDto, errors),
            errors,
            cancellationToken).ConfigureAwait(false);

        IReadOnlyList<TechDefinition> techs = await LoadCategoryAsync(
            fullDirectory, TechsFileName, mode, "Tech",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.Techs : [],
            t => t.Id,
            (json, existingById) => ParseArray<TechCatalogDto, TechDefinition>(json, TechsFileName, "Tech", existingById, d => d.Id, MapTechDto, errors),
            errors,
            cancellationToken).ConfigureAwait(false);

        IReadOnlyList<PlanetArchetypeDefinition> planets = await LoadCategoryAsync(
            fullDirectory, PlanetsFileName, mode, "PlanetArchetype",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.PlanetArchetypes : [],
            p => p.Id,
            (json, existingById) => ParseArray<PlanetArchetypeCatalogDto, PlanetArchetypeDefinition>(json, PlanetsFileName, "PlanetArchetype", existingById, d => d.Id, MapPlanetDto, errors),
            errors,
            cancellationToken).ConfigureAwait(false);

        IReadOnlyList<CityBuildingDefinition> cityBuildings = await LoadCategoryAsync(
            fullDirectory, CityBuildingsFileName, mode, "CityBuilding",
            mode == CatalogLoadMode.MergeWithDefaults ? GameContentCatalog.Default.CityBuildings : [],
            b => b.Id,
            (json, existingById) => ParseArray<CityBuildingCatalogDto, CityBuildingDefinition>(json, CityBuildingsFileName, "CityBuilding", existingById, d => d.Id, MapCityBuildingDto, errors),
            errors,
            cancellationToken).ConfigureAwait(false);

        return FinalizeAndValidate(biomes, units, sites, techs, planets, cityBuildings, errors);
    }

    private IReadOnlyList<T> LoadCategory<T>(
        string fullDirectory,
        string fileName,
        CatalogLoadMode mode,
        string categoryLabel,
        IReadOnlyList<T> defaults,
        Func<T, string> getId,
        Func<string, IReadOnlyDictionary<string, T>?, List<T>> parseJson,
        List<string> errors)
    {
        string filePath = ResolveSafeFilePath(fullDirectory, fileName);
        int errStart = errors.Count;
        if (!TryProbeFileExists(filePath, fileName, categoryLabel, errors))
        {
            if (errors.Count == errStart && mode == CatalogLoadMode.Complete)
            {
                errors.Add($"Required {categoryLabel} catalog file '{fileName}' was not found in '{fullDirectory}'.");
            }

            return defaults;
        }

        string json;
        try
        {
            json = File.ReadAllText(filePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Failed to read {categoryLabel} catalog file '{fileName}': {ex.Message}");
            return defaults;
        }

        Dictionary<string, T>? existingById = mode == CatalogLoadMode.MergeWithDefaults
            ? defaults.ToDictionary(getId, StringComparer.Ordinal)
            : null;
        List<T> parsed = parseJson(json, existingById);
        return mode == CatalogLoadMode.MergeWithDefaults
            ? MergeEntries(defaults, parsed, getId)
            : parsed;
    }

    private async Task<IReadOnlyList<T>> LoadCategoryAsync<T>(
        string fullDirectory,
        string fileName,
        CatalogLoadMode mode,
        string categoryLabel,
        IReadOnlyList<T> defaults,
        Func<T, string> getId,
        Func<string, IReadOnlyDictionary<string, T>?, List<T>> parseJson,
        List<string> errors,
        CancellationToken cancellationToken)
    {
        string filePath = ResolveSafeFilePath(fullDirectory, fileName);
        int errStart = errors.Count;
        if (!TryProbeFileExists(filePath, fileName, categoryLabel, errors))
        {
            if (errors.Count == errStart && mode == CatalogLoadMode.Complete)
            {
                errors.Add($"Required {categoryLabel} catalog file '{fileName}' was not found in '{fullDirectory}'.");
            }

            return defaults;
        }

        string json;
        try
        {
            json = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Failed to read {categoryLabel} catalog file '{fileName}': {ex.Message}");
            return defaults;
        }

        Dictionary<string, T>? existingById = mode == CatalogLoadMode.MergeWithDefaults
            ? defaults.ToDictionary(getId, StringComparer.Ordinal)
            : null;
        List<T> parsed = parseJson(json, existingById);
        return mode == CatalogLoadMode.MergeWithDefaults
            ? MergeEntries(defaults, parsed, getId)
            : parsed;
    }

    private static bool TryProbeDirectoryExists(string fullDirectory, List<string> errors)
    {
        try
        {
            FileAttributes attrs = File.GetAttributes(fullDirectory);
            if ((attrs & FileAttributes.Directory) == 0)
            {
                errors.Add($"Expected a catalog directory at '{fullDirectory}', but found a file.");
                return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Failed to access catalog directory '{fullDirectory}': {ex.Message}");
            return false;
        }
    }

    private static bool TryProbeFileExists(string filePath, string fileName, string categoryLabel, List<string> errors)
    {
        try
        {
            FileAttributes attrs = File.GetAttributes(filePath);
            if ((attrs & FileAttributes.Directory) != 0)
            {
                errors.Add($"Expected a JSON file at '{fileName}', but found a directory.");
                return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Failed to access {categoryLabel} catalog file '{fileName}': {ex.Message}");
            return false;
        }
    }

    private static (string TempPath, string DestPath) StageJsonArray<TDto>(string filePath, List<TDto> dtos)
    {
        string json = JsonSerializer.Serialize(dtos, SerializerOptions);
        string directory = Path.GetDirectoryName(filePath)
            ?? throw new InvalidOperationException($"Cannot resolve parent directory for '{filePath}'.");
        string tempPath = Path.Combine(directory, $".{Path.GetFileName(filePath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(tempPath, json);
            return (tempPath, filePath);
        }
        catch
        {
            TryDeleteBestEffort(tempPath);
            throw;
        }
    }
}
