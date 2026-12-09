using System.Diagnostics.CodeAnalysis;

namespace Civitas.Application.Localization;

/// <summary>
/// Engine-free localization service supporting live runtime language switching,
/// culture-aware formatting, and key-catalog inspection.
/// </summary>
public interface ILocalizationService
{
    /// <summary>
    /// Gets the currently active language.
    /// </summary>
    CivitasLanguage CurrentLanguage { get; }

    /// <summary>
    /// Raised immediately after <see cref="CurrentLanguage"/> changes.
    /// </summary>
    [SuppressMessage(
        "Design",
        "CA1003:Use generic event handler instances",
        Justification = "Public contract intentionally exposes EventHandler<CivitasLanguage> for direct enum payload delivery.")]
    event EventHandler<CivitasLanguage>? LanguageChanged;

    /// <summary>
    /// Switches the active language and raises <see cref="LanguageChanged"/> when the value changes.
    /// </summary>
    void SetLanguage(CivitasLanguage language);

    /// <summary>
    /// Returns the localized string for <paramref name="key"/>, or <c>[key]</c> if missing.
    /// </summary>
    [SuppressMessage(
        "Naming",
        "CA1716:Identifiers should not match keywords",
        Justification = "Get(string key) is the established ILocalizationService lookup contract.")]
    string Get(string key);

    /// <summary>
    /// Formats the localized template for <paramref name="key"/> using the active language's <see cref="System.Globalization.CultureInfo"/>.
    /// Never throws on missing keys or invalid format placeholders.
    /// </summary>
    string Format(string key, params object[] args);

    /// <summary>
    /// Returns the immutable key-value catalog loaded for <paramref name="language"/>.
    /// </summary>
    IReadOnlyDictionary<string, string> GetCatalog(CivitasLanguage language);
}
