namespace Civitas.Rendering.Contracts.Space;

public static partial class GalaxyBlueprintGenerator
{
    private static IReadOnlyList<SpaceResourceBlueprint> CreateSolSpaceResources()
    {
        return
        [
            new("sol-res-durantium", SpaceResourceKind.DurantiumAsteroids,
                "Durantium-Asteroiden", "Durantium Asteroids",
                "Strategisches Erz", "Strategic Ore",
                20.2f, 0.085f, 18.0f, 0.06f, 3, 0, 1,
                "Reiches metallisch-goldenes Durantium-Erzfeld im Haupt-Asteroidengürtel zwischen Mars und Jupiter.",
                "Rich metallic-gold Durantium ore cluster in the main asteroid belt between Mars and Jupiter."),
            new("sol-res-elerium", SpaceResourceKind.EleriumCrystal,
                "Elerium-Kristall", "Elerium Crystal",
                "Quanten-Kristall", "Quantum Crystal",
                14.8f, 0.11f, 118.0f, 0.12f, 2, 2, 3,
                "Schwebende cyan-smaragdgrüne Elerium-Kristallspitze mit hoher Energie-Resonanz.",
                "Floating cyan-emerald Elerium crystal spire radiating clean quantum energy."),
            new("sol-res-antimatter", SpaceResourceKind.AntimatterCloud,
                "Antimaterie-Wolke", "Antimatter Cloud",
                "Hochenergie-Anomalie", "High-Energy Anomaly",
                26.8f, 0.062f, 248.0f, -0.10f, 2, 1, 4,
                "Pulsierender violett-magentafarbener Plasma-Wirbel nahe der Jupiter-Trojaner-Bahn.",
                "Pulsing violet-magenta plasma vortex drifting near Jupiter's Trojan orbit."),
            new("sol-res-precursor", SpaceResourceKind.PrecursorRelic,
                "Vorläufer-Relikt", "Precursor Relic",
                "Uraltes Artefakt", "Ancient Artifact",
                34.2f, 0.044f, 64.0f, 0.16f, 1, 4, 2,
                "Uralter geometrischer Monolith-Ring aus Gold und Türkis jenseits der Saturnbahn.",
                "Ancient geometric golden-teal monolith ring drifting beyond Saturn's orbit."),
        ];
    }

    private static IReadOnlyList<SpaceResourceBlueprint> CreateKeplerSpaceResources()
    {
        return
        [
            new("kepler-res-promethion", SpaceResourceKind.PromethionNebula,
                "Promethion-Nebel", "Promethion Nebula",
                "Kosmischer Nebel", "Cosmic Nebula",
                15.8f, 0.092f, 88.0f, 0.08f, 2, 2, 3,
                "Goldener strahlender Promethion-Nebel im inneren Kepler-Asteroidengürtel.",
                "Golden radiant Promethion nebula pocket in Kepler's inner asteroid belt."),
            new("kepler-res-elerium", SpaceResourceKind.EleriumCrystal,
                "Elerium-Kristall", "Elerium Crystal",
                "Quanten-Kristall", "Quantum Crystal",
                22.8f, 0.068f, 245.0f, -0.11f, 2, 3, 2,
                "Leuchtender cyan-smaragdgrüner Kristall-Cluster im Orbit um Kepler-442c.",
                "Luminous cyan-emerald crystal spire orbiting outside Kepler-442c."),
            new("kepler-res-thulium", SpaceResourceKind.ThuliumIsotope,
                "Thulium-Isotop", "Thulium Isotope",
                "Seltenes Isotop", "Rare Isotope",
                30.2f, 0.048f, 14.0f, 0.14f, 3, 2, 1,
                "Tiefkobaltblauer strahlender Isotopen-Splitter am Eisrand des Kepler-Systems.",
                "Deep cobalt glowing isotope shard along the icy rim of the Kepler system."),
        ];
    }

    private static List<SpaceResourceBlueprint> CreateProceduralSpaceResources(string systemId, string systemName, ref int state)
    {
        SpaceResourceKind[] pool =
        [
            SpaceResourceKind.DurantiumAsteroids,
            SpaceResourceKind.AntimatterCloud,
            SpaceResourceKind.EleriumCrystal,
            SpaceResourceKind.PromethionNebula,
            SpaceResourceKind.ThuliumIsotope,
            SpaceResourceKind.PrecursorRelic,
        ];

        int count = 2 + NextIndex(ref state, 2);
        var used = new HashSet<SpaceResourceKind>();
        var list = new List<SpaceResourceBlueprint>(count);

        for (int i = 0; i < count; i++)
        {
            SpaceResourceKind kind = pool[(NextIndex(ref state, pool.Length) + i) % pool.Length];
            while (!used.Add(kind))
            {
                kind = (SpaceResourceKind)(((int)kind + 1) % pool.Length);
            }

            float orbitR = 13.5f + i * 7.8f + NextUnitFloat(ref state) * 3.2f;
            float orbitSpd = MathF.Max(0.04f, 0.12f - i * 0.025f);
            float angle = NextUnitFloat(ref state) * 360.0f;
            float incl = (NextUnitFloat(ref state) - 0.5f) * 0.28f;

            (string nDe, string nEn, string cDe, string cEn, int sY, int rY, int eY, string dDe, string dEn) = kind switch
            {
                SpaceResourceKind.DurantiumAsteroids => (
                    "Durantium-Asteroiden", "Durantium Asteroids", "Strategisches Erz", "Strategic Ore", 3, 0, 1,
                    $"Metallisch-goldenes Durantium-Erzfeld im {systemName}-Sektor.",
                    $"Warm metallic-gold Durantium ore cluster in the {systemName} sector."),
                SpaceResourceKind.AntimatterCloud => (
                    "Antimaterie-Wolke", "Antimatter Cloud", "Hochenergie-Anomalie", "High-Energy Anomaly", 2, 1, 4,
                    $"Pulsierender violett-magentafarbener Plasma-Wirbel im {systemName}-System.",
                    $"Pulsing violet-magenta plasma vortex in the {systemName} system."),
                SpaceResourceKind.EleriumCrystal => (
                    "Elerium-Kristall", "Elerium Crystal", "Quanten-Kristall", "Quantum Crystal", 2, 2, 3,
                    $"Leuchtende cyan-smaragdgrüne Elerium-Kristallspitze im {systemName}-System.",
                    $"Luminous cyan-emerald floating Elerium crystal spire in {systemName}."),
                SpaceResourceKind.PromethionNebula => (
                    "Promethion-Nebel", "Promethion Nebula", "Kosmischer Nebel", "Cosmic Nebula", 2, 2, 3,
                    $"Goldener strahlender Promethion-Nebel im {systemName}-System.",
                    $"Golden radiant Promethion nebula pocket in {systemName}."),
                SpaceResourceKind.ThuliumIsotope => (
                    "Thulium-Isotop", "Thulium Isotope", "Seltenes Isotop", "Rare Isotope", 3, 2, 1,
                    $"Tiefkobaltblauer leuchtender Thulium-Splitter im {systemName}-System.",
                    $"Deep cobalt glowing Thulium shard in the {systemName} system."),
                _ => (
                    "Vorläufer-Relikt", "Precursor Relic", "Uraltes Artefakt", "Ancient Artifact", 1, 4, 2,
                    $"Geometrischer Monolith-Ring einer uralten Zivilisation im {systemName}-System.",
                    $"Ancient geometric golden-teal monolith ring in the {systemName} system."),
            };

            list.Add(new SpaceResourceBlueprint(
                Id: $"{systemId}-res-{i + 1}",
                Kind: kind,
                NameDe: nDe,
                NameEn: nEn,
                CategoryDe: cDe,
                CategoryEn: cEn,
                OrbitRadius: MathF.Round(orbitR, 2),
                OrbitSpeed: MathF.Round(orbitSpd, 3),
                InitialAngleDegrees: MathF.Round(angle, 1),
                OrbitInclination: MathF.Round(incl, 3),
                StrategicYield: sY,
                ResearchYield: rY,
                EnergyYield: eY,
                DescriptionDe: dDe,
                DescriptionEn: dEn));
        }

        return list;
    }
}
