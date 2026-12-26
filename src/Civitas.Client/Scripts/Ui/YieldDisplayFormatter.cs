using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Civitas.Application.Localization;
using Civitas.Core.Economy;

namespace Civitas.Client;

/// <summary>
/// Formats <see cref="ResourceYield"/> values and expands compact yield codes
/// (<c>+7F +7M +7C</c>) into full localized resource names for HUD &amp; overlay readouts.
/// </summary>
internal static partial class YieldDisplayFormatter
{
    [GeneratedRegex(@"(?<![A-Za-z0-9])(?<prefix>\+?)(?<num>\d+)(?<code>SM|FF|EX|Ex|F|M|E|C)(?![A-Za-z0-9])")]
    private static partial Regex CompactYieldTokenRegex();

    public static string FormatYield(
        ResourceYield yield,
        ILocalizationService loc,
        bool includeZero = false,
        string separator = ", ",
        string prefix = "+",
        string? zeroFallback = null)
    {
        ArgumentNullException.ThrowIfNull(loc);

        var parts = new List<string>(7);
        AppendIfIncluded(parts, yield.Food, ResourceKind.Food, loc, includeZero, prefix);
        AppendIfIncluded(parts, yield.Materials, ResourceKind.Materials, loc, includeZero, prefix);
        AppendIfIncluded(parts, yield.Energy, ResourceKind.Energy, loc, includeZero, prefix);
        AppendIfIncluded(parts, yield.Credits, ResourceKind.Credits, loc, includeZero, prefix);
        AppendIfIncluded(parts, yield.SpaceMetals, ResourceKind.SpaceMetals, loc, includeZero: false, prefix);
        AppendIfIncluded(parts, yield.FusionFuel, ResourceKind.FusionFuel, loc, includeZero: false, prefix);
        AppendIfIncluded(parts, yield.Exotics, ResourceKind.Exotics, loc, includeZero: false, prefix);

        if (parts.Count == 0)
        {
            return zeroFallback ?? loc.Get("inspector.planet.yield_zero_short");
        }

        return string.Join(separator, parts);
    }

    public static string ExpandCompactYieldTokens(string text, ILocalizationService loc)
    {
        ArgumentNullException.ThrowIfNull(loc);
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        MatchCollection matches = CompactYieldTokenRegex().Matches(text);
        if (matches.Count == 0)
        {
            return text;
        }

        var sb = new StringBuilder(text.Length + (matches.Count * 8));
        int cursor = 0;
        bool hasPreviousToken = false;

        foreach (Match match in matches)
        {
            string gap = text[cursor..match.Index];
            if (hasPreviousToken && IsYieldTokenSeparator(gap))
            {
                sb.Append(", ");
            }
            else
            {
                sb.Append(gap);
            }

            string code = match.Groups["code"].Value;
            ResourceKind? kind = code switch
            {
                "F" => ResourceKind.Food,
                "M" => ResourceKind.Materials,
                "E" => ResourceKind.Energy,
                "C" => ResourceKind.Credits,
                "SM" => ResourceKind.SpaceMetals,
                "FF" => ResourceKind.FusionFuel,
                "EX" or "Ex" => ResourceKind.Exotics,
                _ => null,
            };

            if (kind.HasValue)
            {
                string prefix = match.Groups["prefix"].Value;
                string num = match.Groups["num"].Value;
                string resourceName = loc.GetResourceName(kind.Value);
                sb.Append(prefix).Append(num).Append(' ').Append(resourceName);
                hasPreviousToken = true;
            }
            else
            {
                sb.Append(match.Value);
                hasPreviousToken = false;
            }

            cursor = match.Index + match.Length;
        }

        sb.Append(text[cursor..]);
        return sb.ToString();
    }

    private static bool IsYieldTokenSeparator(string gap)
    {
        if (string.IsNullOrEmpty(gap))
        {
            return false;
        }

        foreach (char ch in gap)
        {
            if (!char.IsWhiteSpace(ch) && ch != '·')
            {
                return false;
            }
        }

        return true;
    }

    private static void AppendIfIncluded(
        List<string> parts,
        int amount,
        ResourceKind kind,
        ILocalizationService loc,
        bool includeZero,
        string prefix)
    {
        if (amount <= 0 && !includeZero)
        {
            return;
        }

        parts.Add(string.Create(CultureInfo.InvariantCulture, $"{prefix}{amount} {loc.GetResourceName(kind)}"));
    }
}
