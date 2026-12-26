using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class SelectionInspectorPresenter
{
    private SelectionInspectorSnapshot InspectStarSystem(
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
        string systemName = domainSystem?.Name ?? (isHomeSystem ? "Sol" : _localization.Get("inspector.galaxy.system_subtitle"));
        string activePlanetName = ResolveActivePlanetName(campaign);

        SpaceUnitState? explicitUnit = ResolveSpaceUnit(sysSession.Units, selectedSpaceUnitId);
        HexCoord resolvedCoord = selectedCoord ?? explicitUnit?.Position ?? sysMap.EarthCoord;

        if (!TryResolveCanonicalCoord(sysMap.Dimensions, resolvedCoord, out HexCoord canonicalCoord))
        {
            return new SelectionInspectorSnapshot(
                Scale: MapScale.StarSystem,
                Title: _localization.Format("inspector.starsys.title", systemName),
                Subtitle: _localization.Get("inspector.starsys.orbital_view"),
                CoordBadge: "--",
                SummaryLine: _localization.Get("inspector.starsys.empty_summary"),
                IsUnexplored: false,
                SettlementSummary: settlementSummary,
                Properties: [],
                UnitStats: null,
                ControlsHint: _localization.Format("inspector.starsys.hint_empty", activePlanetName),
                StatusNotice: statusNotice);
        }

        (int col, int row) = canonicalCoord.ToOffset();
        string coordBadge = FormatOffset(col, row);
        VisibilityState vis = isFogEnabled ? sysMap.Fog.GetVisibility(col, row) : VisibilityState.Visible;

        if (vis == VisibilityState.Unexplored)
        {
            string sectorNote = _localization.Format("inspector.starsys.outer_orbit", systemName);
            return new SelectionInspectorSnapshot(
                Scale: MapScale.StarSystem,
                Title: _localization.Get("inspector.starsys.unexplored_title"),
                Subtitle: _localization.Format("inspector.starsys.unexplored_subtitle", systemName),
                CoordBadge: coordBadge,
                SummaryLine: _localization.Get("inspector.starsys.unexplored_summary"),
                IsUnexplored: true,
                SettlementSummary: settlementSummary,
                Properties:
                [
                    new(PropLabel("Visibility"), _localization.Get("inspector.planet.unexplored_val"), InspectorPropertyTone.Muted, sectorNote),
                    new(PropLabel("Telemetry"), _localization.Get("inspector.starsys.no_sensor_lock"), InspectorPropertyTone.Muted, sectorNote),
                ],
                UnitStats: null,
                ControlsHint: _localization.Format("inspector.starsys.unexplored_hint", activePlanetName),
                StatusNotice: statusNotice,
                HeaderTooltip: sectorNote);
        }

        SpaceObjectKind obj = sysMap.GetObject(col, row);
        TileResourceDeposit? deposit = sysMap.GetResourceDeposit(col, row);
        SpaceUnitState? unitAtCoord = ResolveSpaceUnitAtCoord(sysSession.Units, canonicalCoord, explicitUnit);
        InspectorUnitStats? unitStats = BuildSpaceUnitStats(
            sysSession.ContentCatalog,
            unitAtCoord,
            explicitUnit,
            canLand: unitAtCoord is not null && sysSession.CanLandColonyShip(unitAtCoord.Id),
            isAtJumpGate: obj == SpaceObjectKind.JumpGate);

        var properties = new List<InspectorPropertyEntry>(6);
        string title;
        string subtitle;
        string summary;
        string? headerDetail = null;

        switch (obj)
        {
            case SpaceObjectKind.Sun:
                BuildStarSystemSunInfo(domainSystem, sysMap, canonicalCoord, isHomeSystem, systemName, properties, out title, out subtitle, out summary, out headerDetail);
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
                string gateRole = _localization.Get("inspector.starsys.jump_gate_role");
                string gateTraversal = _localization.Get("inspector.starsys.passable_1mp");
                title = _localization.Get("inspector.starsys.jump_gate");
                subtitle = _localization.Format("inspector.starsys.jump_gate_sub", systemName);
                summary = _localization.Get("inspector.starsys.jump_gate_sum");
                headerDetail = string.Create(CultureInfo.InvariantCulture, $"{gateRole} · {gateTraversal}");
                properties.Add(new(PropLabel("Transit"), _localization.Get("inspector.starsys.jump_gate_transit"), InspectorPropertyTone.AccentCyan, headerDetail));
                properties.Add(new(PropLabel("Destination"), _localization.Format("inspector.starsys.jump_gate_dest", systemName), InspectorPropertyTone.AccentBrass, gateTraversal));
                break;

            case SpaceObjectKind.AsteroidBelt:
            case SpaceObjectKind.Nebula:
                string featureSector = _localization.Format("inspector.starsys.system_label", systemName);
                title = obj == SpaceObjectKind.AsteroidBelt
                    ? _localization.Get("inspector.starsys.asteroid_belt")
                    : _localization.Get("inspector.starsys.system_nebula");
                subtitle = _localization.Format("inspector.starsys.spatial_feature", systemName);
                summary = obj == SpaceObjectKind.AsteroidBelt
                    ? _localization.Get("inspector.starsys.asteroid_sum")
                    : _localization.Get("inspector.starsys.nebula_sum");
                headerDetail = featureSector;
                properties.Add(new(PropLabel("Traversal"), _localization.Get("inspector.starsys.passable_1mp"), InspectorPropertyTone.Positive, featureSector));
                if (deposit is { } featureDeposit)
                {
                    properties.Add(new(PropLabel("Deposit"), FormatDepositSummary(featureDeposit), InspectorPropertyTone.AccentBrass, FormatDepositTooltip(featureDeposit)));
                }

                break;

            default:
                string spaceSector = _localization.Format("inspector.starsys.orbit_label", systemName);
                string openVacuum = _localization.Get("inspector.starsys.open_vacuum");
                title = _localization.Get("inspector.starsys.deep_space");
                subtitle = _localization.Format("inspector.starsys.title", systemName);
                summary = _localization.Format("inspector.starsys.deep_space_sum", coordBadge, systemName);
                headerDetail = string.Create(CultureInfo.InvariantCulture, $"{spaceSector} · {openVacuum}");
                properties.Add(new(
                    PropLabel("Visibility"),
                    vis == VisibilityState.Visible
                        ? _localization.Get("inspector.starsys.vis_active")
                        : _localization.Get("inspector.starsys.vis_surveyed"),
                    vis == VisibilityState.Visible ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted,
                    headerDetail));
                if (deposit is { } spaceDeposit)
                {
                    properties.Add(new(PropLabel("Deposit"), FormatDepositSummary(spaceDeposit), InspectorPropertyTone.AccentBrass, FormatDepositTooltip(spaceDeposit)));
                }

                break;
        }

        if (unitStats is not null)
        {
            properties.Add(new(
                PropLabel("Vessel"),
                string.Create(CultureInfo.InvariantCulture, $"{unitStats.OwnerDisplay} · {unitStats.DisplayName} ({unitStats.StatusSummary}) · {_localization.Format("hud.context.vis_format", unitStats.VisionRadius)}"),
                unitStats.IsPlayerOwned ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Warning));
        }

        string headerTooltip = string.IsNullOrWhiteSpace(headerDetail)
            ? string.Create(CultureInfo.InvariantCulture, $"{subtitle}\n{summary}")
            : string.Create(CultureInfo.InvariantCulture, $"{subtitle}\n{headerDetail}\n{summary}");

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
            ControlsHint: _localization.Format("inspector.starsys.hint_main", activePlanetName),
            StatusNotice: statusNotice,
            HeaderTooltip: headerTooltip);
    }

    private void BuildStarSystemSunInfo(
        StarSystem? domainSystem,
        StarSystemMap sysMap,
        HexCoord coord,
        bool isHomeSystem,
        string systemName,
        List<InspectorPropertyEntry> properties,
        out string title,
        out string subtitle,
        out string summary,
        out string headerDetail)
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

        string spectralText = _localization.GetSpectralClassName(spectral);
        string colorText = _localization.GetStarColorName(color);
        string sizeText = _localization.GetStarSizeName(size);
        string outputText = string.Create(_localization.CurrentLanguage.GetCultureInfo(), $"{luminosity:0.00} L☉ · {radiusScale:0.00} R☉");
        headerDetail = string.Create(CultureInfo.InvariantCulture, $"{spectralText} · {outputText}");

        title = sunName;
        subtitle = isPrimary
            ? _localization.Get("inspector.starsys.primary_sun")
            : _localization.Get("inspector.starsys.companion_sun");
        summary = _localization.Format("inspector.starsys.sun_summary", spectralText, colorText, sizeText, systemName);

        properties.Add(new(
            PropLabel("Primary"),
            isPrimary ? _localization.Get("inspector.starsys.primary_sun") : _localization.Get("inspector.starsys.companion_star"),
            isPrimary ? InspectorPropertyTone.AccentBrass : InspectorPropertyTone.Neutral,
            headerDetail));
        properties.Add(new(
            PropLabel("Class"),
            string.Create(CultureInfo.InvariantCulture, $"{colorText} · {sizeText}"),
            InspectorPropertyTone.AccentCyan,
            headerDetail));
        string starGroupLabel = totalSuns == 1
            ? _localization.Get("inspector.starsys.star_single")
            : totalSuns == 2
                ? _localization.Get("inspector.starsys.star_binary")
                : _localization.Get("inspector.starsys.star_trinary");
        properties.Add(new(
            PropLabel("SystemSuns"),
            string.Create(CultureInfo.InvariantCulture, $"{totalSuns} {starGroupLabel}"),
            InspectorPropertyTone.Neutral,
            outputText));
    }

    private void BuildStarSystemBodyInfo(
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
        PlanetDescriptor? descriptor = sysMap.FindPlanetAt(coord)
            ?? (obj == SpaceObjectKind.Moon ? sysMap.FindMoonAt(coord) ?? sysMap.MoonDescriptor : null);
        bool isHomeEarth = isHomeSystem && obj == SpaceObjectKind.Earth;

        PlanetBodyKind legacyBodyKind = descriptor?.BodyKind ?? domainPlanet?.BodyKind ?? obj switch
        {
            SpaceObjectKind.Moon => PlanetBodyKind.Moon,
            SpaceObjectKind.Earth => PlanetBodyKind.Terrestrial,
            _ => descriptor?.Kind switch
            {
                PlanetKind.Mars or PlanetKind.AridMars => PlanetBodyKind.DesertWorld,
                PlanetKind.IceWorld => PlanetBodyKind.IceWorld,
                PlanetKind.VolcanicToxic => PlanetBodyKind.Volcanic,
                PlanetKind.EarthLike => PlanetBodyKind.Terrestrial,
                _ => PlanetBodyKind.Barren,
            },
        };

        string fallbackMoonName = isHomeSystem
            ? "Luna"
            : _localization.Format("inspector.starsys.moon_fallback", systemName);
        string rawBodyName = domainPlanet?.Name
            ?? descriptor?.Name
            ?? (obj == SpaceObjectKind.Moon ? fallbackMoonName : (isHomeEarth ? "Earth" : _localization.Get("inspector.starsys.planetary_body")));
        string bodyName = _localization.GetCelestialBodyName(rawBodyName);

        PlanetKind resolvedKind = obj == SpaceObjectKind.Earth
            ? PlanetKind.EarthLike
            : descriptor?.Kind ?? legacyBodyKind switch
            {
                PlanetBodyKind.DesertWorld => PlanetKind.AridMars,
                PlanetBodyKind.Moon => PlanetKind.AridMars,
                PlanetBodyKind.IceWorld => PlanetKind.IceWorld,
                PlanetBodyKind.Volcanic => PlanetKind.VolcanicToxic,
                _ => PlanetKind.EarthLike,
            };
        string? requestedArchetypeId = domainPlanet?.PlanetArchetypeId
            ?? (descriptor is not null
                ? descriptor.ArchetypeId
                : obj == SpaceObjectKind.Moon &&
                  sysSession.ContentCatalog.TryGetPlanetArchetype("planet.lunar_moon", out PlanetArchetypeDefinition? moonArch) &&
                  moonArch.BodyKind == PlanetBodyKind.Moon
                    ? "planet.lunar_moon"
                    : null);
        bool allowImplicit = descriptor?.AllowImplicitCatalogArchetype ?? true;
        PlanetBodyKind bodyKind = Civitas.Core.Universe.UniverseBuilder.ResolveBodyArchetypeOrFallback(
            sysSession.ContentCatalog,
            resolvedKind,
            legacyBodyKind,
            requestedArchetypeId,
            allowImplicit,
            out string? resolvedArchetypeId);
        PlanetArchetypeDefinition? planetArch = allowImplicit || resolvedArchetypeId is not null
            ? GameContentCatalog.ResolvePlanetArchetype(
                sysSession.ContentCatalog,
                resolvedKind,
                bodyKind,
                resolvedArchetypeId)
            : null;
        bool supportsWeather = planetArch?.HasAtmosphere ?? bodyKind.SupportsWeather();
        string atmosphereText = supportsWeather
            ? _localization.Get("inspector.starsys.atmosphere_active")
            : _localization.Get("inspector.planet.airless");
        string bodyKindText = _localization.GetPlanetBodyDisplayName(planetArch, bodyKind);

        string colonizationText;
        InspectorPropertyTone colonyTone;
        PlanetTurnSession? surveyedSession = null;
        if (isHomeEarth)
        {
            surveyedSession = campaign.HomePlanetSession;
            int camps = surveyedSession.CountSettlements(SettlementStage.PioneerCamp) + surveyedSession.CountSettlements(SettlementStage.Outpost);
            int cities = surveyedSession.CountSettlements(SettlementStage.City);
            colonizationText = camps + cities > 0
                ? _localization.Format("inspector.starsys.homeworld_counts", camps, cities)
                : _localization.Get("inspector.starsys.homeworld_active");
            colonyTone = InspectorPropertyTone.Positive;
        }
        else if (sysSession.TryGetColonizedPlanet(coord, out ColonizedBody? colony) && colony is not null)
        {
            surveyedSession = colony.Session;
            int camps = surveyedSession.CountSettlements(SettlementStage.PioneerCamp) + surveyedSession.CountSettlements(SettlementStage.Outpost);
            int cities = surveyedSession.CountSettlements(SettlementStage.City);
            colonizationText = _localization.Format("inspector.starsys.colonized_counts", camps, cities);
            colonyTone = InspectorPropertyTone.Positive;
        }
        else
        {
            colonizationText = _localization.Get("inspector.starsys.uncolonized");
            colonyTone = InspectorPropertyTone.AccentBrass;
        }

        string potentialText = ResolvePlanetResourcePotential(bodyKind, descriptor?.Kind, surveyedSession, isFogEnabled, orbitDeposit);
        string drillDownText = isSimRevealed
            ? _localization.Get("inspector.starsys.drill_ready")
            : _localization.Get("inspector.starsys.drill_locked");

        title = bodyName;
        string locationTag = isHomeEarth
            ? _localization.Get("inspector.starsys.homeworld")
            : domainSystem?.Name ?? _localization.Get("inspector.starsys.orbit");
        subtitle = string.Create(CultureInfo.InvariantCulture, $"{bodyKindText} · {locationTag}");
        string? solSummary = null;
        if (isHomeSystem && isSimRevealed)
        {
            string solKey = string.Create(CultureInfo.InvariantCulture, $"inspector.starsys.sol_summary.{rawBodyName}");
            if (_localization.TryGet(solKey, out string candidate))
            {
                solSummary = candidate;
            }
        }

        summary = solSummary ?? (isSimRevealed
            ? _localization.Format("inspector.starsys.body_sum_ready", bodyName, bodyKindText, atmosphereText)
            : _localization.Format("inspector.starsys.body_sum_locked", bodyName, bodyKindText, atmosphereText));

        properties.Add(new(PropLabel("BodyKind"), bodyKindText, InspectorPropertyTone.AccentCyan, subtitle));
        properties.Add(new(PropLabel("Atmosphere"), atmosphereText, supportsWeather ? InspectorPropertyTone.Positive : InspectorPropertyTone.Muted, summary));
        properties.Add(new(PropLabel("Colony"), colonizationText, colonyTone, locationTag));
        properties.Add(new(PropLabel("Potential"), potentialText, InspectorPropertyTone.AccentBrass, orbitDeposit is { } d ? FormatDepositTooltip(d) : bodyKindText));
        if (orbitDeposit is { } dep)
        {
            properties.Add(new(PropLabel("OrbitYield"), FormatDepositSummary(dep), InspectorPropertyTone.AccentBrass, FormatDepositTooltip(dep)));
        }

        properties.Add(new(PropLabel("DrillDown"), drillDownText, isSimRevealed ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted, summary));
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

    private string ResolvePlanetResourcePotential(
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

            return _localization.Format("inspector.starsys.surveyed_deposits", revealedDeposits);
        }

        if (orbitDeposit is { } dep)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{_localization.GetDepositFlavorName(dep.Flavor)} (+{dep.YieldPerTurn}/t)");
        }

        return bodyKind switch
        {
            PlanetBodyKind.Moon => _localization.Get("inspector.starsys.potential_moon"),
            PlanetBodyKind.DesertWorld => planetKind == PlanetKind.Mars
                ? _localization.Get("inspector.starsys.potential_mars")
                : _localization.Get("inspector.starsys.potential_desert"),
            PlanetBodyKind.IceWorld => _localization.Get("inspector.starsys.potential_ice"),
            PlanetBodyKind.GasGiant => _localization.Get("inspector.starsys.potential_gas"),
            PlanetBodyKind.Terrestrial => _localization.Get("inspector.starsys.potential_terrestrial"),
            PlanetBodyKind.Volcanic => _localization.Get("inspector.starsys.potential_volcanic"),
            _ => _localization.Get("inspector.starsys.potential_barren"),
        };
    }
}
