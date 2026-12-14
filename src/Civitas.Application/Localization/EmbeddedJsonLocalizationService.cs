using System.Collections.Frozen;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Civitas.Application.Localization;

/// <summary>
/// Loads localization catalogs from embedded JSON resources (<c>Localization/Catalogs/{culture}.json</c>)
/// and provides thread-safe, serialized live language switching with fail-safe key lookup and formatting.
/// </summary>
public sealed class EmbeddedJsonLocalizationService : ILocalizationService
{
    private readonly FrozenDictionary<CivitasLanguage, FrozenDictionary<string, string>> _catalogs;
    private readonly object _syncRoot = new();
    private readonly Queue<CivitasLanguage> _pendingLanguages = new();
    private int _currentLanguage;
    private bool _isDispatching;

    /// <summary>
    /// Initializes a new instance loading embedded <c>en-US</c> and <c>de-DE</c> JSON catalogs.
    /// If a non-English catalog is unavailable or invalid, it degrades safely to English fallback.
    /// </summary>
    public EmbeddedJsonLocalizationService(
        CivitasLanguage initialLanguage = CivitasLanguage.English,
        IReadOnlyDictionary<CivitasLanguage, IReadOnlyDictionary<string, string>>? externalOverrides = null)
    {
        if (!Enum.IsDefined(initialLanguage))
        {
            throw new ArgumentOutOfRangeException(nameof(initialLanguage), initialLanguage, "Unsupported CivitasLanguage value.");
        }

        Assembly assembly = typeof(EmbeddedJsonLocalizationService).Assembly;
        _catalogs = new Dictionary<CivitasLanguage, FrozenDictionary<string, string>>
        {
            [CivitasLanguage.English] = MergeCatalogOverrides(LoadRequiredCatalog(assembly, CivitasLanguage.English), externalOverrides, CivitasLanguage.English),
            [CivitasLanguage.German] = MergeCatalogOverrides(TryLoadOptionalCatalog(assembly, CivitasLanguage.German), externalOverrides, CivitasLanguage.German),
        }.ToFrozenDictionary();

        _currentLanguage = (int)initialLanguage;
    }

    private static FrozenDictionary<string, string> MergeCatalogOverrides(
        FrozenDictionary<string, string> embedded,
        IReadOnlyDictionary<CivitasLanguage, IReadOnlyDictionary<string, string>>? externalOverrides,
        CivitasLanguage language)
    {
        if (externalOverrides is null ||
            !externalOverrides.TryGetValue(language, out IReadOnlyDictionary<string, string>? overrides) ||
            overrides.Count == 0)
        {
            return embedded;
        }

        var merged = new Dictionary<string, string>(embedded, StringComparer.Ordinal);
        foreach ((string key, string value) in overrides)
        {
            if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(value))
            {
                merged[key] = value;
            }
        }

        return merged.ToFrozenDictionary(StringComparer.Ordinal);
    }

    internal EmbeddedJsonLocalizationService(
        IReadOnlyDictionary<CivitasLanguage, IReadOnlyDictionary<string, string>> catalogs,
        CivitasLanguage initialLanguage = CivitasLanguage.English)
    {
        ArgumentNullException.ThrowIfNull(catalogs);
        if (!Enum.IsDefined(initialLanguage))
        {
            throw new ArgumentOutOfRangeException(nameof(initialLanguage), initialLanguage, "Unsupported CivitasLanguage value.");
        }

        var frozen = new Dictionary<CivitasLanguage, FrozenDictionary<string, string>>(catalogs.Count);
        foreach ((CivitasLanguage lang, IReadOnlyDictionary<string, string> entries) in catalogs)
        {
            frozen[lang] = entries.ToFrozenDictionary(StringComparer.Ordinal);
        }

        _catalogs = frozen.ToFrozenDictionary();
        _currentLanguage = (int)initialLanguage;
    }

    /// <inheritdoc />
    public CivitasLanguage CurrentLanguage => (CivitasLanguage)Volatile.Read(ref _currentLanguage);

    /// <inheritdoc />
    public event EventHandler<CivitasLanguage>? LanguageChanged;

    /// <inheritdoc />
    public void SetLanguage(CivitasLanguage language)
    {
        if (!Enum.IsDefined(language))
        {
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unsupported CivitasLanguage value.");
        }

        // Serialize state updates and event notifications while queuing reentrant same-thread switches
        // so subscribers always receive LanguageChanged events in strict FIFO transition order.
        lock (_syncRoot)
        {
            if (_isDispatching)
            {
                _pendingLanguages.Enqueue(language);
                return;
            }

            if (_currentLanguage == (int)language)
            {
                return;
            }

            _isDispatching = true;
            try
            {
                CivitasLanguage next = language;
                while (true)
                {
                    if (_currentLanguage != (int)next)
                    {
                        Volatile.Write(ref _currentLanguage, (int)next);
                        LanguageChanged?.Invoke(this, next);
                    }

                    if (_pendingLanguages.Count == 0)
                    {
                        break;
                    }

                    next = _pendingLanguages.Dequeue();
                }
            }
            finally
            {
                _isDispatching = false;
                _pendingLanguages.Clear();
            }
        }
    }

    /// <inheritdoc />
    public string Get(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        CivitasLanguage active = CurrentLanguage;
        return TryResolveTemplate(active, key, out string value)
            ? value
            : string.Create(CultureInfo.InvariantCulture, $"[{key}]");
    }

    /// <inheritdoc />
    public string Format(string key, params object[] args)
    {
        ArgumentNullException.ThrowIfNull(key);

        CivitasLanguage active = CurrentLanguage;
        if (!TryResolveTemplate(active, key, out string template))
        {
            return string.Create(CultureInfo.InvariantCulture, $"[{key}]");
        }

        if (args is null || args.Length == 0)
        {
            return template;
        }

        try
        {
            return string.Format(active.GetCultureInfo(), template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> GetCatalog(CivitasLanguage language)
    {
        if (!Enum.IsDefined(language))
        {
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unsupported CivitasLanguage value.");
        }

        return _catalogs.TryGetValue(language, out FrozenDictionary<string, string>? catalog)
            ? catalog
            : FrozenDictionary<string, string>.Empty;
    }

    internal static EmbeddedJsonLocalizationService CreateFromStreams(
        Stream englishStream,
        Stream? germanStream,
        CivitasLanguage initialLanguage = CivitasLanguage.English)
    {
        ArgumentNullException.ThrowIfNull(englishStream);
        if (!Enum.IsDefined(initialLanguage))
        {
            throw new ArgumentOutOfRangeException(nameof(initialLanguage), initialLanguage, "Unsupported CivitasLanguage value.");
        }

        FrozenDictionary<string, string> enCatalog = DeserializeCatalogStream(englishStream, "en-US");
        FrozenDictionary<string, string> deCatalog;
        if (germanStream is null)
        {
            deCatalog = FrozenDictionary<string, string>.Empty;
        }
        else
        {
            try
            {
                deCatalog = DeserializeCatalogStream(germanStream, "de-DE");
            }
            catch (Exception ex) when (ex is InvalidOperationException or JsonException)
            {
                deCatalog = FrozenDictionary<string, string>.Empty;
            }
        }

        var map = new Dictionary<CivitasLanguage, IReadOnlyDictionary<string, string>>
        {
            [CivitasLanguage.English] = enCatalog,
            [CivitasLanguage.German] = deCatalog,
        };
        return new EmbeddedJsonLocalizationService(map, initialLanguage);
    }

    private bool TryResolveTemplate(CivitasLanguage activeLanguage, string key, out string value)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            value = string.Empty;
            return false;
        }

        if (_catalogs.TryGetValue(activeLanguage, out FrozenDictionary<string, string>? activeCatalog) &&
            activeCatalog.TryGetValue(key, out string? localized) &&
            !string.IsNullOrEmpty(localized))
        {
            value = localized;
            return true;
        }

        if (activeLanguage != CivitasLanguage.English &&
            _catalogs.TryGetValue(CivitasLanguage.English, out FrozenDictionary<string, string>? fallbackCatalog) &&
            fallbackCatalog.TryGetValue(key, out string? fallback) &&
            !string.IsNullOrEmpty(fallback))
        {
            value = fallback;
            return true;
        }

        value = string.Empty;
        return false;
    }

    private static FrozenDictionary<string, string> LoadRequiredCatalog(Assembly assembly, CivitasLanguage language)
    {
        string cultureCode = language.ToCultureCode();
        string expectedSuffix = $".Localization.Catalogs.{cultureCode}.json";
        string? resourceName = FindManifestResourceName(assembly, expectedSuffix)
            ?? throw new InvalidOperationException(
                $"Embedded localization catalog ending with '{expectedSuffix}' was not found in '{assembly.FullName}'.");

        using Stream? stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Unable to open embedded localization stream '{resourceName}'.");

        return DeserializeCatalogStream(stream, resourceName);
    }

    private static FrozenDictionary<string, string> TryLoadOptionalCatalog(Assembly assembly, CivitasLanguage language)
    {
        string cultureCode = language.ToCultureCode();
        string expectedSuffix = $".Localization.Catalogs.{cultureCode}.json";
        string? resourceName = FindManifestResourceName(assembly, expectedSuffix);
        if (resourceName is null)
        {
            return FrozenDictionary<string, string>.Empty;
        }

        try
        {
            using Stream? stream = assembly.GetManifestResourceStream(resourceName);
            return stream is null
                ? FrozenDictionary<string, string>.Empty
                : DeserializeCatalogStream(stream, resourceName);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException or IOException)
        {
            return FrozenDictionary<string, string>.Empty;
        }
    }

    private static string? FindManifestResourceName(Assembly assembly, string expectedSuffix)
    {
        foreach (string candidate in assembly.GetManifestResourceNames())
        {
            if (candidate.EndsWith(expectedSuffix, StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        return null;
    }

    private static FrozenDictionary<string, string> DeserializeCatalogStream(Stream stream, string resourceName)
    {
        Dictionary<string, string>? parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
        if (parsed is null || parsed.Count == 0)
        {
            throw new InvalidOperationException($"Localization catalog '{resourceName}' is empty or invalid JSON.");
        }

        return parsed.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
