using System.Globalization;

namespace Civitas.Application.Localization;

/// <summary>
/// Supported UI and presentation languages in Civitas.
/// </summary>
public enum CivitasLanguage
{
    English = 0,
    German = 1,
}

/// <summary>
/// Culture-code conversion and display helpers for <see cref="CivitasLanguage"/>.
/// </summary>
public static class CivitasLanguageExtensions
{
    /// <summary>
    /// Returns the BCP-47 culture tag (<c>en-US</c> or <c>de-DE</c>) for <paramref name="language"/>.
    /// </summary>
    public static string ToCultureCode(this CivitasLanguage language) =>
        language switch
        {
            CivitasLanguage.English => "en-US",
            CivitasLanguage.German => "de-DE",
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, "Unsupported CivitasLanguage value."),
        };

    /// <summary>
    /// Returns the <see cref="CultureInfo"/> matching <paramref name="language"/>.
    /// </summary>
    public static CultureInfo GetCultureInfo(this CivitasLanguage language) =>
        CultureInfo.GetCultureInfo(language.ToCultureCode());

    /// <summary>
    /// Returns the native display label for <paramref name="language"/> (<c>English</c> or <c>Deutsch</c>).
    /// </summary>
    public static string GetNativeDisplayName(this CivitasLanguage language) =>
        language switch
        {
            CivitasLanguage.English => "English",
            CivitasLanguage.German => "Deutsch",
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, "Unsupported CivitasLanguage value."),
        };

    /// <summary>
    /// Cycles to the next supported <see cref="CivitasLanguage"/>.
    /// </summary>
    public static CivitasLanguage ToggleNext(this CivitasLanguage language) =>
        language switch
        {
            CivitasLanguage.English => CivitasLanguage.German,
            CivitasLanguage.German => CivitasLanguage.English,
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, "Unsupported CivitasLanguage value."),
        };

    /// <summary>
    /// Parses a culture tag or language name (such as <c>en-US</c>, <c>de-DE</c>, <c>en</c>, <c>de</c>,
    /// <c>English</c>, <c>German</c>, or <c>Deutsch</c>) into a <see cref="CivitasLanguage"/>.
    /// </summary>
    public static bool TryParseCultureCode(string? value, out CivitasLanguage language)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            language = CivitasLanguage.English;
            return false;
        }

        string normalized = value.Trim();
        if (string.Equals(normalized, "en-US", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(normalized, "en", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(normalized, "English", StringComparison.OrdinalIgnoreCase))
        {
            language = CivitasLanguage.English;
            return true;
        }

        if (string.Equals(normalized, "de-DE", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(normalized, "de", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(normalized, "German", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(normalized, "Deutsch", StringComparison.OrdinalIgnoreCase))
        {
            language = CivitasLanguage.German;
            return true;
        }

        language = CivitasLanguage.English;
        return false;
    }
}
