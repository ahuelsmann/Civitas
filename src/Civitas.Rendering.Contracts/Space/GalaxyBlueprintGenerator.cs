using System.Globalization;

namespace Civitas.Rendering.Contracts.Space;

/// <summary>
/// Deterministic generator for the canonical Civitas 3 spiral galaxy blueprint.
/// </summary>
public static partial class GalaxyBlueprintGenerator
{
    public const int CanonicalSeed = 2026114;

    private sealed record StarSeed(
        string Id,
        string Name,
        StarSpectralKind Spectral,
        float X,
        float Y,
        float Z,
        float StarRadius,
        string RingAccent,
        int PlanetCount,
        string DescriptionDe,
        string DescriptionEn);

    private static readonly string[] OuterSpiralStarIds =
    [
        "aldebaran", "betelgeuse", "canopus", "fomalhaut", "mira", "procyon",
        "bellatrix", "achernar", "hadar", "alnilam", "castor", "pollux",
        "shaula", "mimosa", "adhara", "regor", "wezen", "sargas",
        "mirfak", "dubhe", "alioth", "alkaid", "avior", "menkalinan",
        "atria", "peacock", "elnath", "alhena", "saiph", "kochab",
        "rasalhague", "algol", "denebola", "alpheratz", "hamal", "diphda",
        "nunki", "enif", "markab", "schedar", "naos", "suhail",
        "mizar", "merak", "phecda", "megrez", "kaus", "aludra",
    ];

    /// <summary>
    /// Creates the canonical 3-arm spiral galaxy with 30 named star systems (including SOL and KEPLER),
    /// 3 glowing orange-amber Wormholes, and a connected Master-of-Orion-style star-lane constellation web.
    /// </summary>
    public static GalaxyMapBlueprint CreateCanonicalCivitasGalaxy()
    {
        return BuildGalaxyWithStarCount(30, CanonicalSeed, 48.0f, "Civitas 3 — Milchstraße & Orion-Sektor");
    }

    /// <summary>
    /// Creates a deterministic hardware-scaled spiral galaxy sized for the specified <see cref="HardwareResourceProfile"/>
    /// (24 / 36 / 54 / 72 star systems + 3 wormholes), always preserving SOL, KEPLER, and the canonical wormholes.
    /// </summary>
    public static GalaxyMapBlueprint CreateScaledCivitasGalaxy(HardwareResourceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        float galaxyRadius = profile.Tier switch
        {
            HardwareTier.Epic => 58.0f,
            HardwareTier.Grand => 53.0f,
            _ => 48.0f,
        };
        string name = $"Civitas 3 — Galaxie ({profile.Tier} · {profile.TargetStarSystemCount} Systeme)";
        return BuildGalaxyWithStarCount(profile.TargetStarSystemCount, CanonicalSeed, galaxyRadius, name);
    }

    /// <summary>
    /// Creates a deterministic hardware-scaled spiral galaxy for the specified <see cref="HardwareTier"/>.
    /// </summary>
    public static GalaxyMapBlueprint CreateScaledCivitasGalaxy(HardwareTier tier)
    {
        return CreateScaledCivitasGalaxy(HardwareResourceProfile.ForTier(tier));
    }

    private static GalaxyMapBlueprint BuildGalaxyWithStarCount(
        int targetStarSystems,
        int seed,
        float galaxyRadius,
        string galaxyName)
    {
        IReadOnlyList<StarSeed> canonicalSeeds = CreateCanonicalStarSeeds();
        var starSeeds = new List<StarSeed>(targetStarSystems + 3);
        var wormholeSeeds = new List<StarSeed>(3);

        foreach (StarSeed item in canonicalSeeds)
        {
            if (item.Spectral == StarSpectralKind.Wormhole)
            {
                wormholeSeeds.Add(item);
            }
            else if (starSeeds.Count < targetStarSystems)
            {
                starSeeds.Add(item);
            }
        }

        int state = seed;
        if (starSeeds.Count < targetStarSystems)
        {
            int extraCount = targetStarSystems - starSeeds.Count;
            AppendOuterSpiralStarSeeds(starSeeds, extraCount, galaxyRadius, ref state);
        }

        starSeeds.AddRange(wormholeSeeds);

        var systems = new List<StarSystemBlueprint>(starSeeds.Count);
        foreach (StarSeed starSeed in starSeeds)
        {
            IReadOnlyList<PlanetBodyBlueprint> planets = starSeed.Id switch
            {
                "sol" => CreateSolPlanets(),
                "kepler" => CreateKeplerPlanets(),
                _ when starSeed.Spectral == StarSpectralKind.Wormhole => [],
                _ => CreateProceduralPlanets(starSeed.Id, starSeed.Name, starSeed.PlanetCount, ref state),
            };

            bool isBinary = starSeed.Spectral == StarSpectralKind.BinaryCyanViolet;
            IReadOnlyList<SpaceResourceBlueprint> resources = starSeed.Id switch
            {
                "sol" => CreateSolSpaceResources(),
                "kepler" => CreateKeplerSpaceResources(),
                _ when starSeed.Spectral == StarSpectralKind.Wormhole => [],
                _ => CreateProceduralSpaceResources(starSeed.Id, starSeed.Name, ref state),
            };

            (float beltInner, float beltOuter, int cometCount) = starSeed.Id switch
            {
                "sol" => (19.3f, 21.4f, 1),
                "kepler" => (15.2f, 17.0f, 1),
                _ when starSeed.Spectral == StarSpectralKind.Wormhole => (0.0f, 0.0f, 0),
                _ => (24.5f + NextUnitFloat(ref state) * 4.5f, 26.8f + NextUnitFloat(ref state) * 4.5f, 1),
            };

            systems.Add(new StarSystemBlueprint(
                Id: starSeed.Id,
                Name: starSeed.Name,
                SpectralKind: starSeed.Spectral,
                GalaxyX: starSeed.X,
                GalaxyY: starSeed.Y,
                GalaxyZ: starSeed.Z,
                StarRadius: starSeed.StarRadius,
                RingAccent: starSeed.RingAccent,
                DescriptionDe: starSeed.DescriptionDe,
                DescriptionEn: starSeed.DescriptionEn,
                Planets: planets,
                SpaceResources: resources,
                IsBinary: isBinary,
                AsteroidBeltInnerRadius: MathF.Round(beltInner, 2),
                AsteroidBeltOuterRadius: MathF.Round(beltOuter, 2),
                CometCount: cometCount));
        }

        IReadOnlyList<StarLaneBlueprint> lanes = BuildConstellationLanes(systems);

        return new GalaxyMapBlueprint(
            Name: galaxyName,
            Seed: seed,
            GalaxyRadius: galaxyRadius,
            DefaultSystemId: "sol",
            Systems: systems,
            StarLanes: lanes);
    }

    private static void AppendOuterSpiralStarSeeds(
        List<StarSeed> existing,
        int extraCount,
        float galaxyRadius,
        ref int state)
    {
        StarSpectralKind[] spectralPool =
        [
            StarSpectralKind.YellowG,
            StarSpectralKind.OrangeK,
            StarSpectralKind.BlueWhiteB,
            StarSpectralKind.RedDwarfM,
            StarSpectralKind.RedSupergiant,
            StarSpectralKind.BinaryCyanViolet,
        ];
        string[] accents = ["none", "none", "cyan", "emerald", "violet", "amber"];

        for (int i = 0; i < extraCount; i++)
        {
            string id = i < OuterSpiralStarIds.Length
                ? OuterSpiralStarIds[i]
                : $"sector-{i + 1:D2}";
            string starName = id.ToUpperInvariant();
            StarSpectralKind spectral = id == "betelgeuse"
                ? StarSpectralKind.RedSupergiant
                : (id == "castor" ? StarSpectralKind.BinaryCyanViolet : spectralPool[NextIndex(ref state, spectralPool.Length)]);
            string accent = id == "betelgeuse" ? "amber" : accents[NextIndex(ref state, accents.Length)];
            int planetCount = 3 + NextIndex(ref state, 3);
            float starRadius = spectral switch
            {
                StarSpectralKind.RedSupergiant => 1.88f + NextUnitFloat(ref state) * 0.24f,
                StarSpectralKind.BlueWhiteB => 1.36f + NextUnitFloat(ref state) * 0.28f,
                StarSpectralKind.RedDwarfM => 0.78f + NextUnitFloat(ref state) * 0.18f,
                _ => 1.02f + NextUnitFloat(ref state) * 0.34f,
            };

            // Place along 3 spiral arms with minimum spacing from existing systems
            int arm = i % 3;
            float armBaseAngle = arm * (MathF.Tau / 3.0f);
            float x = 0.0f;
            float z = 0.0f;
            float y = (NextUnitFloat(ref state) - 0.5f) * 1.4f;

            for (int attempt = 0; attempt < 28; attempt++)
            {
                float radialFrac = 0.42f + 0.54f * NextUnitFloat(ref state);
                float r = radialFrac * (galaxyRadius * 0.92f);
                float spiralTwist = r * 0.055f;
                float jitter = (NextUnitFloat(ref state) - 0.5f) * 0.58f;
                float angle = armBaseAngle + spiralTwist + jitter;
                float candX = MathF.Cos(angle) * r;
                float candZ = MathF.Sin(angle) * r * 0.72f;

                if (candX * candX + candZ * candZ < 11.0f * 11.0f)
                {
                    continue;
                }

                bool tooClose = false;
                for (int j = 0; j < existing.Count; j++)
                {
                    float dx = existing[j].X - candX;
                    float dz = existing[j].Z - candZ;
                    if (dx * dx + dz * dz < 4.4f * 4.4f)
                    {
                        tooClose = true;
                        break;
                    }
                }

                x = candX;
                z = candZ;
                if (!tooClose)
                {
                    break;
                }
            }

            existing.Add(new StarSeed(
                Id: id,
                Name: starName,
                Spectral: spectral,
                X: MathF.Round(x, 2),
                Y: MathF.Round(y, 2),
                Z: MathF.Round(z, 2),
                StarRadius: MathF.Round(starRadius, 2),
                RingAccent: accent,
                PlanetCount: planetCount,
                DescriptionDe: $"Prozedural generiertes äußeres Spiralarmsystem im Sektor {starName} mit landbaren Welten.",
                DescriptionEn: $"Procedurally generated outer spiral arm system in the {starName} sector with landable worlds."));
        }
    }

    private static IReadOnlyList<StarSeed> CreateCanonicalStarSeeds()
    {
        return
        [
            // Arm 1 (South-West -> West -> North-West) — Sol Sector (Cyan)
            new("sol", "SOL", StarSpectralKind.YellowG, -15.5f, 0.3f, 15.0f, 1.38f, "cyan", 8,
                "Heimatsystem der Menschheit mit der blauen Erde, dem landbaren Mond, Mars und dem Asteroidengürtel.",
                "Humanity's home system with temperate Earth, landable Moon, Mars, and the main asteroid belt."),
            new("proxima", "PROXIMA", StarSpectralKind.RedDwarfM, -24.5f, -0.4f, 19.5f, 0.78f, "cyan", 3,
                "Nächster Nachbarstern im Sol-Sektor — kompakter Roter Zwerg mit felsigen inneren Welten.",
                "Nearest neighbor in the Sol sector — compact red dwarf with rocky inner worlds."),
            new("sirius", "SIRIUS", StarSpectralKind.BlueWhiteB, -26.0f, 0.5f, 9.0f, 1.52f, "cyan", 4,
                "Strahlender Saphir-Riese am Rand des Orion-Spiralarms.",
                "Radiant sapphire blue-white beacon along the Orion spiral arm."),
            new("orion", "ORION", StarSpectralKind.BlueWhiteB, -35.5f, -0.6f, 13.5f, 1.46f, "cyan", 5,
                "Sternenreiche Nebelregion mit ressourcenreichen Gasplaneten.",
                "Nebula-rich star system with resource-bearing gas giants."),
            new("ceti", "CETI", StarSpectralKind.YellowG, -35.0f, 0.2f, 2.5f, 1.12f, "none", 4,
                "Ruhiger Gelber Zwerg mit aussichtsreichen Ozeanwelten.",
                "Calm yellow dwarf with promising ocean worlds."),
            new("rigel", "RIGEL", StarSpectralKind.BlueWhiteB, -42.5f, 0.8f, -4.0f, 1.72f, "none", 3,
                "Gigantischer Saphir-Blauer Überriese am äußeren westlichen Spiralarm.",
                "Colossal sapphire blue supergiant anchoring the outer western spiral arm."),
            new("capella", "CAPELLA", StarSpectralKind.YellowG, -29.0f, -0.3f, -7.5f, 1.18f, "violet", 4,
                "Goldenes Sternensystem am Übergang zum nördlichen Sektor.",
                "Golden star system bridging the northern frontier."),
            new("polaris", "POLARIS", StarSpectralKind.YellowG, -20.5f, 0.6f, -15.5f, 1.22f, "violet", 5,
                "Navigations-Leuchtfeuer hoch über der galaktischen Ebene.",
                "Navigation beacon high above the galactic plane."),
            new("auriga", "AURIGA", StarSpectralKind.OrangeK, -33.5f, -0.5f, -16.5f, 1.05f, "none", 3,
                "Orangener K-Stern inmitten alter Staubwolken.",
                "Orange K-type star nestled inside ancient dust lanes."),
            new("perseus", "PERSEUS", StarSpectralKind.BlueWhiteB, -12.0f, 0.4f, -19.5f, 1.18f, "violet", 4,
                "Junger heißer Stern im nördlichen Perseus-Arm.",
                "Young luminous star along the northern Perseus arm."),

            // Arm 2 (North -> North-East -> East) — Kepler & Lyra Sector (Emerald / Violet)
            new("kepler", "KEPLER", StarSpectralKind.OrangeK, 14.5f, 0.4f, -11.5f, 1.26f, "emerald", 5,
                "Heimat des üppigen Exoplaneten Kepler-442b und eines beringten Gasriesen.",
                "Home to the lush exoplanet Kepler-442b and a ringed gas giant."),
            new("lyra", "LYRA", StarSpectralKind.BlueWhiteB, -2.5f, -0.3f, -14.5f, 1.20f, "violet", 4,
                "Kristallklarer Stern oberhalb des galaktischen Kerns.",
                "Crystalline star poised north of the galactic core."),
            new("vega", "VEGA", StarSpectralKind.BlueWhiteB, 6.5f, 0.7f, -19.0f, 1.30f, "emerald", 5,
                "Heller blauer Hauptreihenstern mit dichtem Trümmerring.",
                "Bright blue main-sequence star with a rich planetary disk."),
            new("deneb", "DENEB", StarSpectralKind.BlueWhiteB, 21.5f, -0.4f, -19.5f, 1.34f, "emerald", 4,
                "Fernes Leuchtfeuer im äußeren nordöstlichen Arm.",
                "Distant beacon along the outer northeastern arm."),
            new("cygnus", "CYGNUS", StarSpectralKind.YellowG, 29.0f, 0.5f, -12.0f, 1.15f, "emerald", 5,
                "Wichtiger Knotenpunkt zwischen Kepler und den äußeren Sektoren.",
                "Key crossroads linking Kepler to the outer sectors."),
            new("altair", "ALTAIR", StarSpectralKind.BlueWhiteB, 23.0f, -0.2f, -2.5f, 1.24f, "none", 4,
                "Schnell rotierender weiß-blauer Stern am Ostrand des Kerns.",
                "Fast-spinning blue-white star east of the galactic core."),
            new("aquila", "AQUILA", StarSpectralKind.OrangeK, 35.5f, 0.6f, -3.5f, 1.08f, "none", 3,
                "Ruhiges Grenzsystem am äußeren Rand der Galaxie.",
                "Quiet frontier system along the outer galactic rim."),
            new("draco", "DRACO", StarSpectralKind.RedDwarfM, 39.5f, -0.5f, 6.0f, 0.96f, "violet", 4,
                "Roter Stern in einem alten, metallreichen Sternhaufen.",
                "Red star inside an ancient metal-rich cluster."),
            new("arcturus", "ARCTURUS", StarSpectralKind.OrangeK, 17.5f, 0.3f, 8.5f, 1.66f, "amber", 5,
                "Leuchtender Bernstein-Oranger Riese mit weiten Planetenbahnen.",
                "Luminous amber-orange giant with wide planetary orbits."),
            new("antares", "ANTARES", StarSpectralKind.RedSupergiant, 28.5f, -0.6f, 13.5f, 2.04f, "amber", 4,
                "Gigantischer Rubin-Karmesinroter Überriese im südöstlichen Sektor.",
                "Colossal ruby-crimson red supergiant in the southeastern sector."),

            // Arm 3 (South-East -> South -> Inner Rim)
            new("spica", "SPICA", StarSpectralKind.BinaryCyanViolet, 14.0f, 0.5f, 19.0f, 1.38f, "violet", 3,
                "Leuchtendes Violett-Cyan-Doppelsternsystem auf dem südlichen Bogen.",
                "Luminous violet-cyan binary star system along the southern arc."),
            new("regulus", "REGULUS", StarSpectralKind.BlueWhiteB, 4.5f, -0.4f, 15.0f, 1.18f, "none", 4,
                "Südliches Kern-Tor zwischen Sol und Arcturus.",
                "Southern core gateway between Sol and Arcturus."),
            new("hydra", "HYDRA", StarSpectralKind.OrangeK, -5.5f, 0.2f, 21.0f, 1.10f, "none", 5,
                "Weitläufiges Planetensystem mit vereisten Außenwelten.",
                "Expansive planetary system with icy outer worlds."),
            new("corvus", "CORVUS", StarSpectralKind.YellowG, -15.0f, -0.5f, 25.0f, 1.08f, "none", 3,
                "Südlicher Außenposten hinter dem Sol-Sektor.",
                "Southern outpost beyond the Sol sector."),
            new("carina", "CARINA", StarSpectralKind.BlueWhiteB, 25.5f, 0.4f, 23.0f, 1.26f, "amber", 4,
                "Sternengeburtsregion im fernen Südosten.",
                "Star-forming region in the far southeast."),
            new("vela", "VELA", StarSpectralKind.OrangeK, 5.5f, 0.6f, 25.5f, 1.06f, "none", 3,
                "Verbindet die südlichen Handelsrouten der Galaxie.",
                "Links the southern trade routes of the galaxy."),
            new("phoenix", "PHOENIX", StarSpectralKind.RedDwarfM, -34.5f, 0.4f, 22.5f, 0.98f, "none", 2,
                "Entlegener Roter Zwerg am südwestlichen Rand.",
                "Remote red dwarf at the southwestern rim."),
            new("centauri", "CENTAURI", StarSpectralKind.BinaryCyanViolet, -14.0f, -0.2f, 4.5f, 1.34f, "cyan", 4,
                "Strahlendes Cyan-Violett-Doppelsternsystem nahe Sol mit zwei kreisenden Sonnen.",
                "Radiant cyan-violet binary star system close to Sol with twin orbiting suns."),
            new("cassiopeia", "CASSIOPEIA", StarSpectralKind.YellowG, -16.5f, 0.5f, -6.0f, 1.14f, "violet", 3,
                "Leuchtender Wachtposten westlich des galaktischen Kerns.",
                "Bright sentinel west of the galactic core."),
            new("andromeda-gate", "TARANDUS", StarSpectralKind.OrangeK, 12.5f, -0.3f, -1.5f, 1.12f, "emerald", 4,
                "Inneres Tor östlich des leuchtenden Galaxiekerns.",
                "Inner gateway east of the luminous galactic core."),

            // 3 Glowing Orange-Amber Wormholes
            new("wormhole-alpha", "WORMHOLE", StarSpectralKind.Wormhole, -23.0f, 0.1f, -23.5f, 1.15f, "amber", 0,
                "Instabiler Wurmloch-Korridor im Nordwest-Sektor.",
                "Unstable wormhole corridor in the northwest sector."),
            new("wormhole-beta", "WORMHOLE", StarSpectralKind.Wormhole, 34.0f, -0.2f, 18.5f, 1.15f, "amber", 0,
                "Tiefraum-Wurmloch im fernen Südost-Spiralarm.",
                "Deep-space wormhole in the far southeast spiral arm."),
            new("wormhole-gamma", "WORMHOLE", StarSpectralKind.Wormhole, -41.0f, 0.2f, 7.5f, 1.15f, "amber", 0,
                "Äußeres Wurmloch-Tor am Westrand der Galaxie.",
                "Outer wormhole gate at the western rim of the galaxy."),
        ];
    }

    private static IReadOnlyList<PlanetBodyBlueprint> CreateSolPlanets()
    {
        return
        [
            new("sol-mercury", "Merkur", PlanetKind.BarrenRock, 6.2f, 0.42f, 22.0f, 0.42f, false, false, null,
                "Sonnennaher, kraterübersäter Gesteinsplanet.",
                "Sun-scorched cratered rocky world."),
            new("sol-venus", "Venus", PlanetKind.DesertWorld, 9.2f, 0.30f, 145.0f, 0.68f, false, false, null,
                "Dichte goldene Schwefelwolken über vulkanischer Kruste.",
                "Dense golden cloud deck over volcanic plains."),
            new("sol-earth", "Erde", PlanetKind.TerrestrialEarth, 13.0f, 0.21f, 38.0f, 0.86f, false, true, "earth",
                "Blaue Heimatwelt — 24×24 Weg-C-Kontinent mit Alpen, Wäldern & Ozeanen.",
                "Blue homeworld — 24x24 Weg C continent with Alps, forests & oceans.",
                Moons:
                [
                    new("sol-moon", "Mond", PlanetKind.BarrenRock, 1.35f, 1.25f, 45.0f, 0.24f,
                        "Landbarer Erdtrabant — 12×12 Mond-Oberfläche mit Mare-Basaltebenen, Tycho-Krater & Erdaufgang.",
                        "Landable natural satellite — 12x12 lunar surface with basalt maria, Tycho crater & Earthrise.",
                        CanLand: true,
                        SurfaceBlueprintId: "moon"),
                ]),
            new("sol-mars", "Mars", PlanetKind.DesertWorld, 17.2f, 0.16f, 212.0f, 0.66f, false, true, "mars",
                "Rostrote Wüstenwelt — landbare 24×24 Weg-C-Oberfläche mit Olympus Mons, Valles Marineris & Polkappen.",
                "Rust-red desert world — landable 24x24 Weg C surface with Olympus Mons, Valles Marineris & polar ice caps.",
                Moons:
                [
                    new("sol-phobos", "Phobos", PlanetKind.BarrenRock, 1.05f, 2.05f, 120.0f, 0.14f,
                        "Innerer, kraterreicher Marsmond auf enger Umlaufbahn.",
                        "Inner cratered Martian moon in a close orbit."),
                ]),
            new("sol-jupiter", "Jupiter", PlanetKind.GasGiantRinged, 23.2f, 0.10f, 308.0f, 1.72f, false, false, null,
                "Gewaltiger Gasriese mit wirbelnden Sturmbändern und Galileischen Monden.",
                "Colossal gas giant with swirling storm bands and Galilean moons.",
                Moons:
                [
                    new("sol-io", "Io", PlanetKind.DesertWorld, 2.55f, 1.65f, 25.0f, 0.22f,
                        "Vulkanisch aktivster Mond im Sol-System mit gelber Schwefelkruste.",
                        "Most volcanically active moon in Sol with sulfurous plains."),
                    new("sol-europa", "Europa", PlanetKind.IceWorld, 3.30f, 1.15f, 148.0f, 0.21f,
                        "Landbarer Eismond — 12×12 zerklüftete Eiskruste mit Kryogeysiren & Jupiter am Sternenhorizont.",
                        "Landable ice moon — 12x12 fractured ice crust with cryogeysers & Jupiter on the starry horizon.",
                        CanLand: true,
                        SurfaceBlueprintId: "europa"),
                    new("sol-ganymede", "Ganymed", PlanetKind.BarrenRock, 4.15f, 0.78f, 276.0f, 0.29f,
                        "Größter Mond des Sol-Systems mit eigenem Magnetfeld.",
                        "Largest moon in the Sol system with its own magnetosphere."),
                ]),
            new("sol-saturn", "Saturn", PlanetKind.GasGiantRinged, 30.8f, 0.075f, 162.0f, 1.44f, true, false, null,
                "Majestätischer Gasriese mit goldenen Eis- und Staubringen.",
                "Majestic gas giant encircled by luminous ice rings.",
                Moons:
                [
                    new("sol-titan", "Titan", PlanetKind.DesertWorld, 4.35f, 0.86f, 64.0f, 0.28f,
                        "Landbarer Saturnmond — 12×12 goldene Methan-Seen, Wassereis-Felsen & beringter Saturn im Bernsteindunst.",
                        "Landable Saturnian moon — 12x12 golden methane lakes, water-ice crags & ringed Saturn in amber haze.",
                        CanLand: true,
                        SurfaceBlueprintId: "titan"),
                ]),
            new("sol-uranus", "Uranus", PlanetKind.IceWorld, 37.2f, 0.055f, 255.0f, 1.02f, true, false, null,
                "Cyanfarbener Eisriese mit zartem Ringsystem.",
                "Pale cyan ice giant with delicate rings.",
                Moons:
                [
                    new("sol-titania", "Titania", PlanetKind.IceWorld, 3.05f, 0.96f, 195.0f, 0.19f,
                        "Größter Uranusmond aus Wassereis und Gesteinsschluchten.",
                        "Largest moon of Uranus carved by icy canyons."),
                ]),
            new("sol-neptune", "Neptun", PlanetKind.OceanWorld, 42.0f, 0.042f, 218.0f, 0.98f, false, false, null,
                "Tiefblauer Eis- und Sturmriese am Rand des Sol-Systems.",
                "Deep cobalt ice giant at the edge of the Sol system.",
                Moons:
                [
                    new("sol-triton", "Triton", PlanetKind.IceWorld, 2.25f, -1.08f, 310.0f, 0.22f,
                        "Rückläufiger Eismond mit Stickstoff-Geysiren am Rand des Sol-Systems.",
                        "Retrograde icy moon with nitrogen geysers at Sol's frontier."),
                ]),
        ];
    }

    private static IReadOnlyList<PlanetBodyBlueprint> CreateKeplerPlanets()
    {
        return
        [
            new("kepler-442a", "Kepler-442a", PlanetKind.BarrenRock, 6.8f, 0.36f, 65.0f, 0.50f, false, false, null,
                "Heißer innerer Gesteinsplanet nahe dem K-Stern.",
                "Hot inner rocky planet orbiting close to the K-star."),
            new("kepler-442b", "Kepler-442b", PlanetKind.ExoplanetLush, 12.2f, 0.22f, 32.0f, 0.96f, false, true, "kepler",
                "Üppiger Super-Erde-Exoplanet — 12×12 Weg-C-Welt mit Amethyst-Wäldern & Türkis-Ozeanen.",
                "Lush super-Earth exoplanet — 12x12 Weg C world with amethyst canopies & teal-indigo oceans."),
            new("kepler-442c", "Kepler-442c", PlanetKind.GasGiantRinged, 19.6f, 0.12f, 195.0f, 1.56f, true, false, null,
                "Beringter Gasriese mit violett-türkisen Wolkenbändern.",
                "Ringed gas giant with violet-teal atmospheric bands."),
            new("kepler-442d", "Kepler-442d", PlanetKind.IceWorld, 26.8f, 0.075f, 310.0f, 0.88f, false, false, null,
                "Leuchtende Eiswelt mit gefrorenen Methan-Gletschern.",
                "Luminous ice world with frozen glaciers."),
            new("kepler-442e", "Kepler-442e", PlanetKind.DesertWorld, 33.4f, 0.052f, 118.0f, 0.74f, false, false, null,
                "Ockerfarbene Dünenwelt am äußeren Rand des Systems.",
                "Ochre desert world at the outer rim of the system."),
        ];
    }

    private static List<PlanetBodyBlueprint> CreateProceduralPlanets(string systemId, string systemName, int count, ref int state)
    {
        PlanetKind[] pool =
        [
            PlanetKind.BarrenRock,
            PlanetKind.DesertWorld,
            PlanetKind.ExoplanetLush,
            PlanetKind.OceanWorld,
            PlanetKind.GasGiantRinged,
            PlanetKind.IceWorld,
        ];

        string[] numerals = ["I", "II", "III", "IV", "V", "VI"];
        var list = new List<PlanetBodyBlueprint>(count);
        float orbit = 7.2f;

        for (int i = 0; i < count; i++)
        {
            PlanetKind kind = i == 0 && count >= 3
                ? PlanetKind.BarrenRock
                : pool[NextIndex(ref state, pool.Length)];
            bool isGas = kind == PlanetKind.GasGiantRinged;
            bool hasRings = isGas && NextUnitFloat(ref state) < 0.65f;
            bool canLand = !isGas;
            string? surfaceId = ResolveSurfacePresetId(kind);
            float radius = isGas ? 1.25f + NextUnitFloat(ref state) * 0.42f : 0.48f + NextUnitFloat(ref state) * 0.42f;
            float speed = MathF.Max(0.045f, 0.34f / (1.0f + i * 0.58f));
            float angle = NextUnitFloat(ref state) * 360.0f;
            string numeral = i < numerals.Length ? numerals[i] : (i + 1).ToString(CultureInfo.InvariantCulture);

            list.Add(new PlanetBodyBlueprint(
                Id: $"{systemId}-{i + 1}",
                Name: $"{systemName} {numeral}",
                Kind: kind,
                OrbitRadius: orbit,
                OrbitSpeed: speed,
                InitialAngleDegrees: angle,
                Radius: radius,
                HasRings: hasRings,
                CanLand: canLand,
                SurfaceBlueprintId: surfaceId,
                SummaryDe: canLand
                    ? "Landbare Welt — dynamische 24×24 Weg-C-Oberfläche beim Hineinzoomen."
                    : "Gasriese im Planetensystem.",
                SummaryEn: canLand
                    ? "Landable world — dynamic 24x24 Weg C surface on zoom-in."
                    : "Gas giant in this star system."));

            orbit += isGas ? 6.6f : 5.1f;
        }

        // Guarantee at least one landable planet in every generated system
        if (list.Count > 0 && !list.Any(p => p.CanLand))
        {
            PlanetBodyBlueprint first = list[0];
            list[0] = first with
            {
                Kind = PlanetKind.ExoplanetLush,
                HasRings = false,
                CanLand = true,
                SurfaceBlueprintId = "kepler",
                SummaryDe = "Landbarer Exoplanet — dynamische 24×24 Weg-C-Oberfläche beim Hineinzoomen.",
                SummaryEn = "Landable exoplanet — dynamic 24x24 Weg C surface on zoom-in.",
            };
        }

        return list;
    }

    /// <summary>
    /// Resolves the canonical Weg C surface preset id (<c>earth</c>, <c>mars</c>, or <c>kepler</c>) for a planet kind.
    /// </summary>
    public static string? ResolveSurfacePresetId(PlanetKind kind)
    {
        return kind switch
        {
            PlanetKind.TerrestrialEarth or PlanetKind.OceanWorld => "earth",
            PlanetKind.DesertWorld or PlanetKind.BarrenRock => "mars",
            PlanetKind.ExoplanetLush or PlanetKind.IceWorld => "kepler",
            _ => null,
        };
    }

    private static int NextIndex(ref int state, int length)
    {
        unchecked
        {
            state = (state * 1103515245) + 12345;
            int value = (state >> 16) & 0x7FFF;
            return value % length;
        }
    }

    private static float NextUnitFloat(ref int state)
    {
        unchecked
        {
            state = (state * 1103515245) + 12345;
            int value = (state >> 16) & 0x7FFF;
            return value / 32768.0f;
        }
    }

    private static List<StarLaneBlueprint> BuildConstellationLanes(List<StarSystemBlueprint> systems)
    {
        var lanes = new List<StarLaneBlueprint>();
        var edgeSet = new HashSet<string>(StringComparer.Ordinal);

        // 1. Connect each system to its 2 nearest neighbors (skipping direct crossings over the galactic core)
        for (int i = 0; i < systems.Count; i++)
        {
            StarSystemBlueprint a = systems[i];
            var candidates = new List<(StarSystemBlueprint Target, float DistSq)>();

            for (int j = 0; j < systems.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                StarSystemBlueprint b = systems[j];
                float dx = a.GalaxyX - b.GalaxyX;
                float dz = a.GalaxyZ - b.GalaxyZ;
                float distSq = dx * dx + dz * dz;
                if (distSq > 26.0f * 26.0f)
                {
                    continue;
                }

                if (CrossesGalacticCore(a.GalaxyX, a.GalaxyZ, b.GalaxyX, b.GalaxyZ, 7.6f))
                {
                    continue;
                }

                candidates.Add((b, distSq));
            }

            candidates.Sort((x, y) => x.DistSq.CompareTo(y.DistSq));
            int maxLinks = a.SpectralKind == StarSpectralKind.Wormhole ? 2 : 3;
            int added = 0;
            foreach ((StarSystemBlueprint target, float distSq) in candidates)
            {
                if (added >= maxLinks)
                {
                    break;
                }

                if (added >= 2 && distSq > 16.5f * 16.5f)
                {
                    break;
                }

                bool isWormhole = a.SpectralKind == StarSpectralKind.Wormhole || target.SpectralKind == StarSpectralKind.Wormhole;
                string accent = ResolveLaneAccent(a, target, isWormhole);
                TryAddLane(lanes, edgeSet, a.Id, target.Id, isWormhole, accent);
                added++;
            }
        }

        // 2. Ensure iconic direct backbone corridors (Sol <-> Centauri, Kepler <-> Tarandus)
        TryAddLane(lanes, edgeSet, "sol", "centauri", false, "cyan");
        TryAddLane(lanes, edgeSet, "kepler", "andromeda-gate", false, "emerald");

        return lanes;
    }

    private static string ResolveLaneAccent(StarSystemBlueprint a, StarSystemBlueprint b, bool isWormhole)
    {
        if (isWormhole)
        {
            return "amber";
        }

        if (a.RingAccent == b.RingAccent && a.RingAccent != "none")
        {
            return a.RingAccent;
        }

        return "slate";
    }

    private static bool CrossesGalacticCore(float ax, float az, float bx, float bz, float coreRadius)
    {
        float abx = bx - ax;
        float abz = bz - az;
        float abLenSq = abx * abx + abz * abz;
        if (abLenSq < 1e-4f)
        {
            return false;
        }

        float t = Math.Clamp(-(ax * abx + az * abz) / abLenSq, 0.0f, 1.0f);
        float px = ax + abx * t;
        float pz = az + abz * t;
        return (px * px + pz * pz) < (coreRadius * coreRadius);
    }

    private static void TryAddLane(
        List<StarLaneBlueprint> lanes,
        HashSet<string> edgeSet,
        string fromId,
        string toId,
        bool isWormholeLink,
        string accentColor)
    {
        string key = string.CompareOrdinal(fromId, toId) < 0
            ? $"{fromId}|{toId}"
            : $"{toId}|{fromId}";
        if (edgeSet.Add(key))
        {
            lanes.Add(new StarLaneBlueprint(fromId, toId, isWormholeLink, accentColor));
        }
    }
}
