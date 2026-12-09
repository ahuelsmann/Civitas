using System.Globalization;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class SelectionInspectorPresenter
{
    private static SelectionInspectorSnapshot InspectStarSystem(
        MultiScaleCampaignSession campaign,
        HexCoord? selectedCoord,
        bool isFogEnabled,
        int? selectedSpaceUnitId,
        string settlementSummary,
        string? statusNotice)
    {
        StarSystemTurnSession sysSession = campaign.ActiveStarSystemSession;
        StarSystemMap sysMap = sysSession.Map;
        StarSystem? domainSystem = campaign.Universe.FindStarSystem(campaign.ActiveStarSystemCoord);
        bool isHomeSystem = ReferenceEquals(sysSession, campaign.HomeStarSystemSession);
        string systemName = domainSystem?.Name ?? (isHomeSystem ? "Sol" : "Star System");
        string activePlanetName = ResolveActivePlanetName(campaign);

        SpaceUnitState? explicitUnit = ResolveSpaceUnit(sysSession.Units, selectedSpaceUnitId);
        HexCoord resolvedCoord = selectedCoord ?? explicitUnit?.Position ?? sysMap.EarthCoord;

        if (!TryResolveCanonicalCoord(sysMap.Dimensions, resolvedCoord, out HexCoord canonicalCoord))
        {
            return new SelectionInspectorSnapshot(
                Scale: MapScale.StarSystem,
                Title: string.Create(CultureInfo.InvariantCulture, $"{systemName} Star System"),
                Subtitle: "Orbital View",
                CoordBadge: "--",
                SummaryLine: "Click any star, planet, moon, jump gate, or deep space hex to inspect.",
                IsUnexplored: false,
                SettlementSummary: settlementSummary,
                Properties: [],
                UnitStats: null,
                ControlsHint: string.Create(CultureInfo.InvariantCulture, $"1 {activePlanetName} · 2 System · 3 Galaxy · Tab 2D/3D · O Fog · Enter Turn"),
                StatusNotice: statusNotice);
        }

        (int col, int row) = canonicalCoord.ToOffset();
        string coordBadge = FormatOffset(col, row);
        VisibilityState vis = isFogEnabled ? sysMap.Fog.GetVisibility(col, row) : VisibilityState.Visible;

        if (vis == VisibilityState.Unexplored)
        {
            return new SelectionInspectorSnapshot(
                Scale: MapScale.StarSystem,
                Title: "Unexplored Space",
                Subtitle: string.Create(CultureInfo.InvariantCulture, $"{systemName} System · Nebula Fog"),
                CoordBadge: coordBadge,
                SummaryLine: "Uncharted orbital sector. Launch or move a Space Probe to survey.",
                IsUnexplored: true,
                SettlementSummary: settlementSummary,
                Properties:
                [
                    new("Visibility", "Unexplored", InspectorPropertyTone.Muted),
                    new("Sector", string.Create(CultureInfo.InvariantCulture, $"{systemName} Outer Orbit"), InspectorPropertyTone.Muted),
                    new("Telemetry", "No Sensor Lock", InspectorPropertyTone.Muted),
                ],
                UnitStats: null,
                ControlsHint: string.Create(CultureInfo.InvariantCulture, $"1 {activePlanetName} · P Probe · C Colony · O Fog · Enter Turn"),
                StatusNotice: statusNotice);
        }

        SpaceObjectKind obj = sysMap.GetObject(col, row);
        TileResourceDeposit? deposit = sysMap.GetResourceDeposit(col, row);
        SpaceUnitState? unitAtCoord = ResolveSpaceUnitAtCoord(sysSession.Units, canonicalCoord, explicitUnit);
        InspectorUnitStats? unitStats = BuildSpaceUnitStats(
            unitAtCoord,
            explicitUnit,
            canLand: unitAtCoord is not null && sysSession.CanLandColonyShip(unitAtCoord.Id),
            isAtJumpGate: obj == SpaceObjectKind.JumpGate);

        var properties = new List<InspectorPropertyEntry>(8);
        string title;
        string subtitle;
        string summary;

        switch (obj)
        {
            case SpaceObjectKind.Sun:
                BuildStarSystemSunInfo(domainSystem, sysMap, canonicalCoord, isHomeSystem, systemName, properties, out title, out subtitle, out summary);
                break;

            case SpaceObjectKind.Earth:
            case SpaceObjectKind.Moon:
            case SpaceObjectKind.Planet:
                BuildStarSystemBodyInfo(
                    campaign,
                    sysSession,
                    sysMap,
                    domainSystem,
                    canonicalCoord,
                    obj,
                    isHomeSystem,
                    systemName,
                    isFogEnabled,
                    sysMap.Fog.GetVisibility(col, row) != VisibilityState.Unexplored,
                    deposit,
                    properties,
                    out title,
                    out subtitle,
                    out summary);
                break;

            case SpaceObjectKind.JumpGate:
                title = "Jump Gate";
                subtitle = string.Create(CultureInfo.InvariantCulture, $"{systemName} · Interstellar Transit");
                summary = "Stabilized warp conduit linking this star system to the Galactic Sector.";
                properties.Add(new("Role", "Interstellar Transit Gate", InspectorPropertyTone.AccentCyan));
                properties.Add(new("Destination", string.Create(CultureInfo.InvariantCulture, $"Galactic Sector ({systemName} Beacon)"), InspectorPropertyTone.AccentBrass));
                properties.Add(new("Transit", "Move vessel onto gate & press [J]", InspectorPropertyTone.Neutral));
                properties.Add(new("Traversal", "Passable (1 MP)", InspectorPropertyTone.Positive));
                break;

            case SpaceObjectKind.AsteroidBelt:
            case SpaceObjectKind.Nebula:
                title = obj == SpaceObjectKind.AsteroidBelt ? "Asteroid Belt" : "System Nebula";
                subtitle = string.Create(CultureInfo.InvariantCulture, $"{systemName} · Spatial Feature");
                summary = obj == SpaceObjectKind.AsteroidBelt
                    ? "Mineral-rich orbital debris belt."
                    : "Ionized interstellar dust pocket.";
                properties.Add(new("Sector", string.Create(CultureInfo.InvariantCulture, $"{systemName} System"), InspectorPropertyTone.Neutral));
                properties.Add(new("Traversal", "Passable (1 MP)", InspectorPropertyTone.Positive));
                if (deposit is { } featureDeposit)
                {
                    properties.Add(new("Deposit", FormatDepositSummary(featureDeposit), InspectorPropertyTone.AccentBrass));
                }

                break;

            default:
                title = "Deep Space Sector";
                subtitle = string.Create(CultureInfo.InvariantCulture, $"{systemName} Star System");
                summary = string.Create(CultureInfo.InvariantCulture, $"Open orbital sector at {coordBadge} inside {systemName}.");
                properties.Add(new("Sector", string.Create(CultureInfo.InvariantCulture, $"{systemName} Orbit"), InspectorPropertyTone.Neutral));
                properties.Add(new("Navigation", "Open Vacuum · Passable (1 MP)", InspectorPropertyTone.Positive));
                properties.Add(new("Visibility", vis == VisibilityState.Visible ? "Active Sensor Range" : "Previously Surveyed", vis == VisibilityState.Visible ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted));
                if (deposit is { } spaceDeposit)
                {
                    properties.Add(new("Deposit", FormatDepositSummary(spaceDeposit), InspectorPropertyTone.AccentBrass));
                }

                break;
        }

        if (unitStats is not null)
        {
            properties.Add(new(
                "Vessel",
                string.Create(CultureInfo.InvariantCulture, $"{unitStats.OwnerDisplay} · {unitStats.DisplayName} ({unitStats.StatusSummary}) · Vis {unitStats.VisionRadius}"),
                unitStats.IsPlayerOwned ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Warning));
        }

        return new SelectionInspectorSnapshot(
            Scale: MapScale.StarSystem,
            Title: title,
            Subtitle: subtitle,
            CoordBadge: coordBadge,
            SummaryLine: summary,
            IsUnexplored: false,
            SettlementSummary: settlementSummary,
            Properties: properties,
            UnitStats: unitStats,
            ControlsHint: string.Create(CultureInfo.InvariantCulture, $"1 {activePlanetName} · 2 System · 3 Galaxy · X Auto · L Land · J Gate · Enter Turn"),
            StatusNotice: statusNotice);
    }

    private static void BuildStarSystemSunInfo(
        StarSystem? domainSystem,
        StarSystemMap sysMap,
        HexCoord coord,
        bool isHomeSystem,
        string systemName,
        List<InspectorPropertyEntry> properties,
        out string title,
        out string subtitle,
        out string summary)
    {
        Sun? sun = FindSunAt(domainSystem, coord);
        int totalSuns = domainSystem?.Suns.Count ?? sysMap.SunCoords.Count;
        bool isPrimary = domainSystem is not null
            ? domainSystem.PrimarySun.Coord == coord
            : coord == sysMap.SunCoord;

        string sunName = sun?.Name ?? (isHomeSystem ? "Sol" : systemName);
        SunSpectralClass spectral = sun?.SpectralClass ?? SunSpectralClass.ClassG;
        StarColor color = sun?.Color ?? spectral.GetStarColor();
        StarSize size = sun?.Size ?? spectral.GetStarSize();
        double luminosity = sun?.Luminosity ?? 1.0;
        double radiusScale = sun?.RadiusScale ?? 1.0;

        title = sunName;
        subtitle = isPrimary ? "Primary Sun" : "Companion Sun";
        summary = string.Create(
            CultureInfo.InvariantCulture,
            $"{spectral.GetDisplayName()} ({color} · {size}) anchoring {systemName}.");

        properties.Add(new("Spectral", spectral.GetDisplayName(), InspectorPropertyTone.AccentBrass));
        properties.Add(new("Class", string.Create(CultureInfo.InvariantCulture, $"{color} · {size}"), InspectorPropertyTone.AccentCyan));
        properties.Add(new("Primary", isPrimary ? "Primary Sun" : "Companion Star", isPrimary ? InspectorPropertyTone.AccentBrass : InspectorPropertyTone.Neutral));
        properties.Add(new("System Suns", string.Create(CultureInfo.InvariantCulture, $"{totalSuns} {(totalSuns == 1 ? "Star" : totalSuns == 2 ? "Binary" : "Trinary")}"), InspectorPropertyTone.Neutral));
        properties.Add(new("Output", string.Create(CultureInfo.InvariantCulture, $"{luminosity:0.00} L☉ · {radiusScale:0.00} R☉"), InspectorPropertyTone.Neutral));
    }

    private static void BuildStarSystemBodyInfo(
        MultiScaleCampaignSession campaign,
        StarSystemTurnSession sysSession,
        StarSystemMap sysMap,
        StarSystem? domainSystem,
        HexCoord coord,
        SpaceObjectKind obj,
        bool isHomeSystem,
        string systemName,
        bool isFogEnabled,
        bool isSimRevealed,
        TileResourceDeposit? orbitDeposit,
        List<InspectorPropertyEntry> properties,
        out string title,
        out string subtitle,
        out string summary)
    {
        Planet? domainPlanet = domainSystem?.FindPlanetAt(coord);
        PlanetDescriptor? descriptor = sysMap.FindPlanetAt(coord);
        bool isHomeEarth = isHomeSystem && obj == SpaceObjectKind.Earth;

        PlanetBodyKind bodyKind = domainPlanet?.BodyKind ?? obj switch
        {
            SpaceObjectKind.Moon => PlanetBodyKind.Moon,
            SpaceObjectKind.Earth => PlanetBodyKind.Terrestrial,
            _ => descriptor?.Kind switch
            {
                PlanetKind.Mars or PlanetKind.AridMars => PlanetBodyKind.DesertWorld,
                PlanetKind.IceWorld => PlanetBodyKind.IceWorld,
                PlanetKind.EarthLike => PlanetBodyKind.Terrestrial,
                _ => PlanetBodyKind.Barren,
            },
        };

        string fallbackMoonName = isHomeSystem
            ? "Luna"
            : string.Create(CultureInfo.InvariantCulture, $"{systemName} Moon");
        string bodyName = domainPlanet?.Name
            ?? descriptor?.Name
            ?? (obj == SpaceObjectKind.Moon ? fallbackMoonName : (isHomeEarth ? "Earth" : "Planetary Body"));

        bool supportsWeather = bodyKind.SupportsWeather();
        string atmosphereText = supportsWeather ? "Atmosphere · Weather Active" : "Airless / No Weather";
        string bodyKindText = FormatBodyKindDisplay(bodyKind);

        string colonizationText;
        InspectorPropertyTone colonyTone;
        PlanetTurnSession? surveyedSession = null;
        if (isHomeEarth)
        {
            surveyedSession = campaign.HomePlanetSession;
            int camps = surveyedSession.CountSettlements(SettlementStage.PioneerCamp);
            int cities = surveyedSession.CountSettlements(SettlementStage.City);
            colonizationText = camps + cities > 0
                ? string.Create(CultureInfo.InvariantCulture, $"Homeworld ({camps}C/{cities}City)")
                : "Homeworld (Active)";
            colonyTone = InspectorPropertyTone.Positive;
        }
        else if (sysSession.TryGetColonizedPlanet(coord, out ColonizedBody? colony) && colony is not null)
        {
            surveyedSession = colony.Session;
            int camps = surveyedSession.CountSettlements(SettlementStage.PioneerCamp);
            int cities = surveyedSession.CountSettlements(SettlementStage.City);
            colonizationText = string.Create(CultureInfo.InvariantCulture, $"Colonized ({camps}C/{cities}City)");
            colonyTone = InspectorPropertyTone.Positive;
        }
        else
        {
            colonizationText = "Uncolonized · Ready for Survey";
            colonyTone = InspectorPropertyTone.AccentBrass;
        }

        string potentialText = ResolvePlanetResourcePotential(bodyKind, descriptor?.Kind, surveyedSession, isFogEnabled, orbitDeposit);
        string drillDownText = isSimRevealed
            ? "Double-click or Zoom-In"
            : "Unexplored in Sim (Scout to Enter)";

        title = bodyName;
        subtitle = string.Create(CultureInfo.InvariantCulture, $"{bodyKindText} · {(isHomeEarth ? "Homeworld" : domainSystem?.Name ?? "Orbit")}");
        summary = isSimRevealed
            ? string.Create(CultureInfo.InvariantCulture, $"{bodyName}: {bodyKindText} ({atmosphereText}). Double-click or Zoom-In to enter surface.")
            : string.Create(CultureInfo.InvariantCulture, $"{bodyName}: {bodyKindText} ({atmosphereText}). Send a Space Probe to unlock surface entry.");

        properties.Add(new("Body Kind", bodyKindText, InspectorPropertyTone.AccentCyan));
        properties.Add(new("Atmosphere", atmosphereText, supportsWeather ? InspectorPropertyTone.Positive : InspectorPropertyTone.Muted));
        properties.Add(new("Colony", colonizationText, colonyTone));
        properties.Add(new("Potential", potentialText, InspectorPropertyTone.AccentBrass));
        if (orbitDeposit is { } dep)
        {
            properties.Add(new("Orbit Yield", FormatDepositSummary(dep), InspectorPropertyTone.AccentBrass));
        }

        properties.Add(new("Drill-Down", drillDownText, isSimRevealed ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted));
    }

    private static Sun? FindSunAt(StarSystem? system, HexCoord coord)
    {
        if (system is null)
        {
            return null;
        }

        foreach (Sun sun in system.Suns)
        {
            if (sun.Coord == coord)
            {
                return sun;
            }
        }

        return null;
    }

    private static string FormatBodyKindDisplay(PlanetBodyKind bodyKind) =>
        bodyKind switch
        {
            PlanetBodyKind.Terrestrial => "Terrestrial World",
            PlanetBodyKind.DesertWorld => "Desert World",
            PlanetBodyKind.IceWorld => "Ice World",
            PlanetBodyKind.GasGiant => "Gas Giant",
            PlanetBodyKind.Moon => "Moon (Airless)",
            PlanetBodyKind.Barren => "Barren World",
            _ => bodyKind.ToString(),
        };

    private static string ResolvePlanetResourcePotential(
        PlanetBodyKind bodyKind,
        PlanetKind? planetKind,
        PlanetTurnSession? surveyedSession,
        bool isFogEnabled,
        TileResourceDeposit? orbitDeposit)
    {
        if (surveyedSession is not null)
        {
            int revealedDeposits = 0;
            for (int r = 0; r < surveyedSession.Dimensions.Height; r++)
            {
                for (int c = 0; c < surveyedSession.Dimensions.Width; c++)
                {
                    if (surveyedSession.GetResourceDeposit(c, r).HasValue &&
                        (!isFogEnabled || surveyedSession.Fog.GetVisibility(c, r) != VisibilityState.Unexplored))
                    {
                        revealedDeposits++;
                    }
                }
            }

            return string.Create(CultureInfo.InvariantCulture, $"{revealedDeposits} Surveyed Surface Deposits");
        }

        if (orbitDeposit is { } dep)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{dep.Flavor.GetDisplayName()} (+{dep.YieldPerTurn}/t)");
        }

        return bodyKind switch
        {
            PlanetBodyKind.Moon => "Helium-3, Regolith Minerals",
            PlanetBodyKind.DesertWorld => planetKind == PlanetKind.Mars
                ? "Iron Oxide, Dunes & Polar Ice"
                : "Rare Minerals & Geothermal",
            PlanetBodyKind.IceWorld => "Cryo-Volatiles & Fusion Fuel",
            PlanetBodyKind.GasGiant => "Fusion Gases & Space Metals",
            PlanetBodyKind.Terrestrial => "Rich Biosphere, Water & Ore",
            _ => "Barren Rock & Trace Metals",
        };
    }
}
