using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Catalogs;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class FigureToolboxCatalogTests
{
    [Test]
    public void CatalogIncludesAllStandardUnitsAndModernShowcaseFiguresWithUniqueIds()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(FigureToolboxCatalog.StandardUnitEntries, Has.Count.EqualTo(Enum.GetValues<UnitKind>().Length));
            Assert.That(FigureToolboxCatalog.ShowcaseEntries, Has.Count.EqualTo(Enum.GetValues<ShowcaseFigureKind>().Length));
            Assert.That(FigureToolboxCatalog.SpaceUnitEntries, Has.Count.EqualTo(Enum.GetValues<Civitas.Core.Space.SpaceUnitKind>().Length));
            Assert.That(FigureToolboxCatalog.AllEntries, Has.Count.EqualTo(19));
            Assert.That(FigureToolboxCatalog.AllEntries.Select(static e => e.Id).Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(19));
        }

        foreach (UnitKind unitKind in Enum.GetValues<UnitKind>())
        {
            Assert.That(FigureToolboxCatalog.TryGetByUnitKind(unitKind, out FigureToolboxEntry? entry), Is.True);
            Assert.That(entry!.Category, Is.EqualTo(FigureToolboxCategory.StandardUnits));
            Assert.That(FigureToolboxCatalog.TryGetById(entry.Id, out FigureToolboxEntry? byId), Is.True);
            Assert.That(byId, Is.EqualTo(entry));
        }

        foreach (ShowcaseFigureKind showcaseKind in Enum.GetValues<ShowcaseFigureKind>())
        {
            Assert.That(FigureToolboxCatalog.TryGetByShowcaseKind(showcaseKind, out FigureToolboxEntry? entry), Is.True);
            Assert.That(entry!.Category, Is.EqualTo(FigureToolboxCategory.ModernShowcase));
            Assert.That(FigureToolboxCatalog.TryGetById(entry.Id, out FigureToolboxEntry? byId), Is.True);
            Assert.That(byId, Is.EqualTo(entry));
            Assert.That(FigureToolboxCatalog.GetShowcaseNameKey(showcaseKind), Is.EqualTo(entry.LocalizationNameKey));
        }

        Assert.That(FigureToolboxCatalog.TryGetById(null, out _), Is.False);
        Assert.That(FigureToolboxCatalog.TryGetById("unknown.figure", out _), Is.False);
        Assert.That(FigureToolboxCatalog.TryGetByUnitKind((UnitKind)999, out _), Is.False);
        Assert.That(FigureToolboxCatalog.TryGetByShowcaseKind((ShowcaseFigureKind)999, out _), Is.False);
        Assert.Throws<ArgumentOutOfRangeException>(() => FigureToolboxCatalog.GetShowcaseNameKey((ShowcaseFigureKind)999));
    }

    [Test]
    public void TerrainEligibilityRulesValidateLandWaterAndAirFiguresCleanly()
    {
        FigureToolboxEntry warrior = FigureToolboxCatalog.TryGetByUnitKind(UnitKind.Warrior, out FigureToolboxEntry? w)
            ? w
            : throw new InvalidOperationException("Warrior missing");
        FigureToolboxEntry anadolu = FigureToolboxCatalog.TryGetByShowcaseKind(ShowcaseFigureKind.TcgAnadolu, out FigureToolboxEntry? a)
            ? a
            : throw new InvalidOperationException("TCG Anadolu missing");
        FigureToolboxEntry altay = FigureToolboxCatalog.TryGetByShowcaseKind(ShowcaseFigureKind.AltayMbt, out FigureToolboxEntry? t)
            ? t
            : throw new InvalidOperationException("Altay missing");
        FigureToolboxEntry kaan = FigureToolboxCatalog.TryGetByShowcaseKind(ShowcaseFigureKind.TaiKaan, out FigureToolboxEntry? k)
            ? k
            : throw new InvalidOperationException("TAI KAAN missing");
        FigureToolboxEntry bayraktar = FigureToolboxCatalog.TryGetByShowcaseKind(ShowcaseFigureKind.BayraktarUcav, out FigureToolboxEntry? b)
            ? b
            : throw new InvalidOperationException("Bayraktar missing");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(warrior.CanPlaceOnTerrain(TerrainKind.Grassland), Is.True);
            Assert.That(warrior.CanPlaceOnTerrain(TerrainKind.Ocean), Is.False);
            Assert.That(warrior.CanPlaceOnTerrain(TerrainKind.Mountain), Is.False);

            Assert.That(altay.CanPlaceOnTerrain(TerrainKind.Plains), Is.True);
            Assert.That(altay.CanPlaceOnTerrain(TerrainKind.Hills), Is.True);
            Assert.That(altay.CanPlaceOnTerrain(TerrainKind.Coast), Is.False);
            Assert.That(altay.CanPlaceOnTerrain(TerrainKind.Mountain), Is.False);

            Assert.That(anadolu.CanPlaceOnTerrain(TerrainKind.Ocean), Is.True);
            Assert.That(anadolu.CanPlaceOnTerrain(TerrainKind.Coast), Is.True);
            Assert.That(anadolu.CanPlaceOnTerrain(TerrainKind.CoralReef), Is.True);
            Assert.That(anadolu.CanPlaceOnTerrain(TerrainKind.Grassland), Is.False);

            Assert.That(kaan.CanPlaceOnTerrain(TerrainKind.Mountain), Is.True);
            Assert.That(kaan.CanPlaceOnTerrain(TerrainKind.Ocean), Is.True);
            Assert.That(bayraktar.CanPlaceOnTerrain(TerrainKind.Grassland), Is.True);
            Assert.That(bayraktar.CanPlaceOnTerrain(TerrainKind.Coast), Is.True);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => warrior.CanPlaceOnTerrain((TerrainKind)999));

        var biomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int mtnIdx = biomes.FindIndex(static b => b.TerrainType == TerrainKind.Mountain);
        BiomeDefinition mtn = biomes[mtnIdx];
        biomes[mtnIdx] = new BiomeDefinition(mtn.Id, mtn.TerrainType, mtn.DisplayNameKey, 2, mtn.BaseFood, mtn.BaseMaterials, mtn.BaseEnergy, mtn.BaseCredits, passable: true, mtn.Tags);
        int grassIdx = biomes.FindIndex(static b => b.TerrainType == TerrainKind.Grassland);
        BiomeDefinition grass = biomes[grassIdx];
        biomes[grassIdx] = new BiomeDefinition(grass.Id, grass.TerrainType, grass.DisplayNameKey, 0, grass.BaseFood, grass.BaseMaterials, grass.BaseEnergy, grass.BaseCredits, passable: false, grass.Tags);
        var overrideCatalog = new GameContentCatalog(biomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites, GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(warrior.CanPlaceOnTerrain(TerrainKind.Mountain, overrideCatalog), Is.True);
            Assert.That(warrior.CanPlaceOnTerrain(TerrainKind.Grassland, overrideCatalog), Is.False);
            Assert.That(altay.CanPlaceOnTerrain(TerrainKind.Mountain, overrideCatalog), Is.True);
            Assert.That(kaan.CanPlaceOnTerrain(TerrainKind.Grassland, overrideCatalog), Is.True);
        }
    }

    [Test]
    public void EveryToolboxEntryHasValidEnglishAndGermanLocalizationKeys()
    {
        var en = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        var de = new EmbeddedJsonLocalizationService(CivitasLanguage.German);

        foreach (FigureToolboxEntry entry in FigureToolboxCatalog.AllEntries)
        {
            string enName = en.Get(entry.LocalizationNameKey);
            string deName = de.Get(entry.LocalizationNameKey);
            string enRole = en.Get(entry.LocalizationRoleKey);
            string deRole = de.Get(entry.LocalizationRoleKey);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(enName, Does.Not.StartWith("["));
                Assert.That(deName, Does.Not.StartWith("["));
                Assert.That(enRole, Does.Not.StartWith("["));
                Assert.That(deRole, Does.Not.StartWith("["));
            }
        }
    }
}
