using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed partial class LocalizationServiceTests
{
    [GeneratedRegex(@"\{(\d+)\s*(?:,[^}:]*)?(?::[^}]*)?\}", RegexOptions.CultureInvariant)]
    private static partial Regex FormatPlaceholderRegex();

    [Test]
    public void EnglishAndGermanCatalogsHaveExactKeyParityNonEmptyValuesAndMatchingPlaceholders()
    {
        var service = new EmbeddedJsonLocalizationService();
        IReadOnlyDictionary<string, string> enCatalog = service.GetCatalog(CivitasLanguage.English);
        IReadOnlyDictionary<string, string> deCatalog = service.GetCatalog(CivitasLanguage.German);

        Assert.That(enCatalog, Is.Not.Empty);
        Assert.That(deCatalog, Is.Not.Empty);

        string[] missingInGerman = [.. enCatalog.Keys.Where(key => !deCatalog.ContainsKey(key)).OrderBy(k => k, StringComparer.Ordinal)];
        string[] missingInEnglish = [.. deCatalog.Keys.Where(key => !enCatalog.ContainsKey(key)).OrderBy(k => k, StringComparer.Ordinal)];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(missingInGerman, Is.Empty, $"Keys missing in de-DE.json: {string.Join(", ", missingInGerman)}");
            Assert.That(missingInEnglish, Is.Empty, $"Keys missing in en-US.json: {string.Join(", ", missingInEnglish)}");
        }

        var emptyValues = new List<string>();
        var placeholderMismatches = new List<string>();

        foreach (string key in enCatalog.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            string enValue = enCatalog[key];
            string deValue = deCatalog[key];

            if (string.IsNullOrWhiteSpace(enValue))
            {
                emptyValues.Add($"en-US:{key}");
            }

            if (string.IsNullOrWhiteSpace(deValue))
            {
                emptyValues.Add($"de-DE:{key}");
            }

            int[] enPlaceholders = ExtractPlaceholderIndices(enValue);
            int[] dePlaceholders = ExtractPlaceholderIndices(deValue);
            if (!enPlaceholders.SequenceEqual(dePlaceholders))
            {
                placeholderMismatches.Add(
                    $"{key}: en=[{string.Join(',', enPlaceholders)}] vs de=[{string.Join(',', dePlaceholders)}]");
            }

            AssertValidCompositeFormat(key, "en-US", enValue, enPlaceholders);
            AssertValidCompositeFormat(key, "de-DE", deValue, dePlaceholders);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(emptyValues, Is.Empty, $"Empty localization values: {string.Join(", ", emptyValues)}");
            Assert.That(placeholderMismatches, Is.Empty, $"Placeholder mismatches: {string.Join("; ", placeholderMismatches)}");
        }
    }

    [Test]
    public void SetLanguageFiresLanguageChangedOncePerActualChangeAndSkipsDuplicates()
    {
        var service = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var events = new List<CivitasLanguage>();
        service.LanguageChanged += (_, lang) => events.Add(lang);

        service.SetLanguage(CivitasLanguage.English);
        Assert.That(events, Is.Empty);

        service.SetLanguage(CivitasLanguage.German);
        service.SetLanguage(CivitasLanguage.German);
        service.SetLanguage(CivitasLanguage.English);

        Assert.That(events, Is.EqualTo(new[] { CivitasLanguage.German, CivitasLanguage.English }));
    }

    [Test]
    public void ReentrantSetLanguageDeliversEventsInStrictTransitionOrder()
    {
        var service = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var subscriber1 = new List<CivitasLanguage>();
        var subscriber2 = new List<CivitasLanguage>();
        int reentryCount = 0;

        service.LanguageChanged += (_, lang) =>
        {
            subscriber1.Add(lang);
            if (reentryCount == 0 && lang == CivitasLanguage.German)
            {
                reentryCount++;
                service.SetLanguage(CivitasLanguage.English);
                service.SetLanguage(CivitasLanguage.German);
            }
        };
        service.LanguageChanged += (_, lang) => subscriber2.Add(lang);

        service.SetLanguage(CivitasLanguage.German);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(service.CurrentLanguage, Is.EqualTo(CivitasLanguage.German));
            Assert.That(subscriber1, Is.EqualTo(new[] { CivitasLanguage.German, CivitasLanguage.English, CivitasLanguage.German }));
            Assert.That(subscriber2, Is.EqualTo(new[] { CivitasLanguage.German, CivitasLanguage.English, CivitasLanguage.German }));
        }
    }

    [Test]
    public void GetAndFormatSupportBothCulturesAndFailSafeMissingKeyFallbacks()
    {
        var service = new EmbeddedJsonLocalizationService(CivitasLanguage.English);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(service.CurrentLanguage, Is.EqualTo(CivitasLanguage.English));
            Assert.That(service.Get("pause.resume"), Is.EqualTo("Resume"));
            Assert.That(service.Get("hud.toolbar.turn"), Is.EqualTo("TURN"));
            Assert.That(service.Format("hud.top.turn", 12), Is.EqualTo("Turn 12"));
            Assert.That(service.Format("pause.context", 4, 999, "Earth", "Planet"), Is.EqualTo("Turn 4 · Seed 999 · Earth (Planet)"));
            Assert.That(service.Get("nonexistent.key"), Is.EqualTo("[nonexistent.key]"));
            Assert.That(service.Format("nonexistent.key", 1, 2), Is.EqualTo("[nonexistent.key]"));
            // Missing format argument must fail-safe instead of throwing FormatException.
            Assert.That(service.Format("hud.top.food_tooltip", 42), Is.EqualTo("Food: {0} (+{1} / turn)"));
        }

        service.SetLanguage(CivitasLanguage.German);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(service.CurrentLanguage, Is.EqualTo(CivitasLanguage.German));
            Assert.That(service.Get("pause.resume"), Is.EqualTo("Fortsetzen"));
            Assert.That(service.Get("hud.toolbar.turn"), Is.EqualTo("ZUG"));
            Assert.That(service.Format("hud.top.turn", 12), Is.EqualTo("Zug 12"));
            Assert.That(service.Format("pause.context", 4, 999, "Erde", "Planet"), Is.EqualTo("Zug 4 · Seed 999 · Erde (Planet)"));
            Assert.That(service.Format("hud.top.credits_tooltip", 1234.5m, 10), Is.EqualTo("Credits: 1234,5 (+10 / Zug)"));
        }
    }

    [Test]
    public void CultureCodeHelpersRoundTripAndValidateInvalidEnums()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CivitasLanguage.English.ToCultureCode(), Is.EqualTo("en-US"));
            Assert.That(CivitasLanguage.German.ToCultureCode(), Is.EqualTo("de-DE"));
            Assert.That(CivitasLanguage.English.GetCultureInfo(), Is.EqualTo(CultureInfo.GetCultureInfo("en-US")));
            Assert.That(CivitasLanguage.German.GetCultureInfo(), Is.EqualTo(CultureInfo.GetCultureInfo("de-DE")));
            Assert.That(CivitasLanguage.English.GetNativeDisplayName(), Is.EqualTo("English"));
            Assert.That(CivitasLanguage.German.GetNativeDisplayName(), Is.EqualTo("Deutsch"));
            Assert.That(CivitasLanguage.English.ToggleNext(), Is.EqualTo(CivitasLanguage.German));
            Assert.That(CivitasLanguage.German.ToggleNext(), Is.EqualTo(CivitasLanguage.English));

            Assert.That(CivitasLanguageExtensions.TryParseCultureCode("de-DE", out CivitasLanguage de1), Is.True);
            Assert.That(de1, Is.EqualTo(CivitasLanguage.German));
            Assert.That(CivitasLanguageExtensions.TryParseCultureCode("Deutsch", out CivitasLanguage de2), Is.True);
            Assert.That(de2, Is.EqualTo(CivitasLanguage.German));
            Assert.That(CivitasLanguageExtensions.TryParseCultureCode("en-US", out CivitasLanguage en1), Is.True);
            Assert.That(en1, Is.EqualTo(CivitasLanguage.English));
            Assert.That(CivitasLanguageExtensions.TryParseCultureCode("fr-FR", out _), Is.False);
            Assert.That(CivitasLanguageExtensions.TryParseCultureCode("   ", out _), Is.False);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => ((CivitasLanguage)99).ToCultureCode());
        Assert.Throws<ArgumentOutOfRangeException>(() => new EmbeddedJsonLocalizationService((CivitasLanguage)99));
        var service = new EmbeddedJsonLocalizationService();
        Assert.Throws<ArgumentOutOfRangeException>(() => service.SetLanguage((CivitasLanguage)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.GetCatalog((CivitasLanguage)99));
    }

    [Test]
    public void SelectionInspectorPresenterSwitchesLiveBetweenEnglishAndGerman()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                new WorldSeed(2026UL),
                PlanetDimensions: new HexMapDimensions(22, 14, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                RivalCount: 1,
                RevealStartingSlice: true));

        var localization = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var presenter = new SelectionInspectorPresenter(localization);
        HexCoord settlerCoord = campaign.ActivePlanetSession.Settler.Position;
        int unitId = campaign.ActivePlanetSession.Units[0].Id;

        SelectionInspectorSnapshot enSnap = presenter.Inspect(
            campaign,
            MapScale.Planet,
            settlerCoord,
            isFogEnabled: true,
            selectedPlanetUnitId: unitId,
            isSettlerSelected: true);

        localization.SetLanguage(CivitasLanguage.German);

        SelectionInspectorSnapshot deSnap = presenter.Inspect(
            campaign,
            MapScale.Planet,
            settlerCoord,
            isFogEnabled: true,
            selectedPlanetUnitId: unitId,
            isSettlerSelected: true);

        SelectionInspectorSnapshot deStarSnap = presenter.Inspect(
            campaign,
            MapScale.StarSystem,
            campaign.HomeStarSystemSession.Map.MoonCoord,
            isFogEnabled: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(enSnap.UnitStats!.DisplayName, Is.EqualTo("Settler Family"));
            Assert.That(enSnap.Properties.Any(p => p.Label == "Terrain"), Is.False);
            Assert.That(enSnap.HeaderTooltip, Does.Contain("Terrain:"));
            Assert.That(enSnap.HeaderTooltip, Does.Contain("Weather:"));
            Assert.That(enSnap.HeaderTooltip, Does.Contain("Territory:"));

            Assert.That(deSnap.UnitStats!.DisplayName, Is.EqualTo("Siedler-Familie"));
            Assert.That(deSnap.Title, Does.Contain("Siedler-Familie"));
            Assert.That(deSnap.Title, Does.Contain("Ausgewählt"));
            Assert.That(deSnap.HeaderTooltip, Does.Contain("Gelände:"));
            Assert.That(deSnap.HeaderTooltip, Does.Contain("Wetter:"));
            Assert.That(deSnap.HeaderTooltip, Does.Contain("Gebiet:"));

            Assert.That(deStarSnap.Properties.Any(p => p.Label == "Atmosphäre" && p.Value == "Luftleer / Kein Wetter"), Is.True);
        }
    }

    [Test]
    public void MissingOrCorruptOptionalGermanCatalogDegradesGracefullyToEnglishFallback()
    {
        using var enMissingStream = new MemoryStream(Encoding.UTF8.GetBytes("{\"pause.resume\":\"Resume\"}"));
        EmbeddedJsonLocalizationService missingDe = EmbeddedJsonLocalizationService.CreateFromStreams(
            enMissingStream,
            germanStream: null,
            initialLanguage: CivitasLanguage.German);

        using var enCorruptStream = new MemoryStream(Encoding.UTF8.GetBytes("{\"pause.resume\":\"Resume\"}"));
        using var deCorruptStream = new MemoryStream(Encoding.UTF8.GetBytes("{ invalid json"));
        EmbeddedJsonLocalizationService corruptDe = EmbeddedJsonLocalizationService.CreateFromStreams(
            enCorruptStream,
            deCorruptStream,
            initialLanguage: CivitasLanguage.German);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(missingDe.GetCatalog(CivitasLanguage.German), Is.Empty);
            Assert.That(missingDe.Get("pause.resume"), Is.EqualTo("Resume"));
            Assert.That(missingDe.Get("missing.key"), Is.EqualTo("[missing.key]"));

            Assert.That(corruptDe.GetCatalog(CivitasLanguage.German), Is.Empty);
            Assert.That(corruptDe.Get("pause.resume"), Is.EqualTo("Resume"));
        }
    }

    [Test]
    public void DomainDisplayHelpersLocalizeVariantsWeatherEffectsTerraformAndPlanetKinds()
    {
        var localization = new EmbeddedJsonLocalizationService(CivitasLanguage.German);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                localization.GetTerrainVariantName(TerrainKind.Grassland, TerrainVariant.Standard, PlanetBodyKind.Terrestrial),
                Is.EqualTo("Saftige Wiese"));
            Assert.That(
                localization.GetTerrainVariantName(TerrainKind.Desert, new TerrainVariant(4), PlanetBodyKind.DesertWorld),
                Is.EqualTo("Valles-Graben"));
            Assert.That(
                localization.GetWeatherEffectSummary(WeatherKind.RainCloud, hasSpaceEraEnergyBonus: false),
                Is.EqualTo("+1 Nahrung"));
            Assert.That(
                localization.GetTerraformActionLabel(TerrainTransformationCatalog.GetRule(TerrainKind.Marsh)),
                Is.EqualTo("Sumpf entwässern"));
            Assert.That(
                localization.GetPlanetKindName(PlanetKind.EarthLike),
                Is.EqualTo("Erdähnlich"));
        }
    }

    private static int[] ExtractPlaceholderIndices(string template)
    {
        // Remove escaped braces ('{{' / '}}') so literal braces like '{{0}}' are never mistaken for format arguments.
        string unescaped = template.Replace("{{", string.Empty, StringComparison.Ordinal)
            .Replace("}}", string.Empty, StringComparison.Ordinal);
        var indices = new SortedSet<int>();
        foreach (Match match in FormatPlaceholderRegex().Matches(unescaped))
        {
            if (int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx))
            {
                indices.Add(idx);
            }
        }

        return [.. indices];
    }

    private static void AssertValidCompositeFormat(string key, string culture, string template, int[] placeholders)
    {
        int maxIndex = placeholders.Length > 0 ? placeholders[^1] + 1 : 0;
        object[] dummyArgs = Enumerable.Range(0, maxIndex).Select(static i => (object)i).ToArray();
        Assert.DoesNotThrow(
            () => _ = string.Format(CultureInfo.GetCultureInfo(culture), template, dummyArgs),
            $"Invalid composite format string in {culture} for key '{key}': '{template}'");
    }
}
