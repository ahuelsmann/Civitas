using System.Globalization;
using Civitas.Application.Services;
using Civitas.Application.UndoRedo;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;

namespace Civitas.Client.V2.World;

internal readonly record struct TileYieldInfoV2(int Food, int Materials, int Energy, int Credits)
{
    public bool HasAny => Food > 0 || Materials > 0 || Energy > 0 || Credits > 0;
}

internal sealed partial class CoreWorldAdapterV2
{
    private static readonly JsonCampaignSaveService SaveService = new();
    private static readonly CampaignRestoreService RestoreService = new();

    public bool CanUndo => _undoRedo.CanUndo;
    public bool CanRedo => _undoRedo.CanRedo;

    public bool TryUndo(out string message)
    {
        string? desc = _undoRedo.NextUndoLabel;
        if (_undoRedo.Undo())
        {
            message = string.IsNullOrWhiteSpace(desc) ? "Rückgängig ausgeführt" : $"Rückgängig: {desc}";
            return true;
        }

        message = "Nichts zum Rückgängigmachen.";
        return false;
    }

    public bool TryRedo(out string message)
    {
        string? desc = _undoRedo.NextRedoLabel;
        if (_undoRedo.Redo())
        {
            message = string.IsNullOrWhiteSpace(desc) ? "Wiederholt" : $"Wiederholt: {desc}";
            return true;
        }

        message = "Nichts zum Wiederholen.";
        return false;
    }

    public bool TryRecruitUnit(UnitKind kind, HexCoordV2? anchorHex, out PlanetaryUnitState? recruited, out string message)
    {
        recruited = null;
        HexCoord? selected = anchorHex?.ToCore();
        HexCoord spawnCoord = ActiveSession.ResolveRecruitSpawnCoordForUnit(kind, selected);

        if (!ActiveSession.CanRecruitUnit(kind, spawnCoord, checkCost: true))
        {
            UnitSpec spec = UnitCatalog.GetSpec(kind);
            message = string.Create(
                CultureInfo.InvariantCulture,
                $"{GetGermanUnitName(kind)} nicht verfügbar (Kosten: {FormatCost(spec.RecruitmentCost)} / Tech oder Feld prüfen).");
            return false;
        }

        var cmd = new RecruitUnitCommand(ActiveSession, kind, spawnCoord);
        if (!_undoRedo.Execute(cmd) || cmd.RecruitedUnit is null)
        {
            message = $"Rekrutierung von {GetGermanUnitName(kind)} fehlgeschlagen.";
            return false;
        }

        recruited = cmd.RecruitedUnit;
        message = $"{GetGermanUnitName(kind)} rekrutiert!";
        return true;
    }

    public bool TryUpgradeSettlement(HexCoordV2 hex, out string message)
    {
        HexCoord c = hex.ToCore();
        SettlementStage stage = ActiveSession.GetSettlementStage(c);
        if (stage != SettlementStage.PioneerCamp)
        {
            message = stage == SettlementStage.City
                ? "Siedlung ist bereits eine Stadt."
                : "Kein Pionierlager auf diesem Feld.";
            return false;
        }

        var cmd = new UpgradeSettlementCommand(ActiveSession, c, isSpecializedSite: false);
        if (!_undoRedo.Execute(cmd))
        {
            message = "Ausbau zur Stadt nicht möglich (Ressourcen/Bedingungen prüfen).";
            return false;
        }

        message = "Pionierlager erfolgreich zur Stadt ausgebaut!";
        return true;
    }

    public bool TryBuildTileImprovement(HexCoordV2 hex, TileImprovementKind kind, out string message)
    {
        HexCoord c = hex.ToCore();
        if (!ActiveSession.CanBuildTileImprovement(c, kind, checkCost: true))
        {
            message = $"{GetGermanImprovementName(kind)} hier nicht baubar (Terrain, Tech oder Material prüfen).";
            return false;
        }

        if (!ActiveSession.TryBuildTileImprovement(c, kind))
        {
            message = $"Bau von {GetGermanImprovementName(kind)} fehlgeschlagen.";
            return false;
        }

        message = $"{GetGermanImprovementName(kind)} errichtet!";
        return true;
    }

    public bool TryBuildRoad(int unitId, HexCoordV2 hex, out string message)
    {
        var cmd = new PlanetUnitActionCommand(ActiveSession, unitId, UnitActionKind.BuildRoad, hex.ToCore());
        if (!_undoRedo.Execute(cmd))
        {
            message = "Straße hier nicht baubar (Straßenbauer mit Aktionspunkten erforderlich).";
            return false;
        }

        message = "Straße gebaut!";
        return true;
    }

    public bool TryBuildSpaceport(out string message)
    {
        if (ActiveSession.HasSpaceport)
        {
            message = "Raumhafen bereits aktiv auf diesem Planeten.";
            return false;
        }

        if (!ActiveSession.HasSpaceEraUnlocked())
        {
            message = "Raumhafen [K]: Benötigt Raumfahrt-Epoche in Forschung [F6]!";
            return false;
        }

        var cmd = new BuildSpaceportCommand(_campaign);
        if (!_undoRedo.Execute(cmd))
        {
            message = "Raumhafen [K]: Nicht genügend Ressourcen oder Siedlung fehlt.";
            return false;
        }

        message = "Raumhafen errichtet! Raumsonde [P] & Kolonieschiff [C] freigeschaltet.";
        return true;
    }

    public bool TryLaunchSpaceProbe(out string message)
    {
        if (!_campaign.CanLaunchSpaceUnit(SpaceUnitKind.SpaceProbe))
        {
            message = ActiveSession.HasSpaceport
                ? "Raumsonde [P]: Zu wenig Material/Energie/Credits."
                : "Raumsonde [P]: Benötigt zuerst Raumhafen [K] (Raumfahrt-Tech [F6]).";
            return false;
        }

        SpaceUnitState? unit = _campaign.LaunchSpaceProbe(autoExplore: true);
        if (unit is null)
        {
            message = "Start der Raumsonde fehlgeschlagen.";
            return false;
        }

        message = $"Raumsonde #{unit.Id} erfolgreich ins Sol-System gestartet!";
        return true;
    }

    public bool TryLaunchColonyShip(out string message)
    {
        if (!_campaign.CanLaunchSpaceUnit(SpaceUnitKind.ColonyShip))
        {
            message = ActiveSession.HasSpaceport
                ? "Kolonieschiff [C]: Zu wenig Ressourcen oder Kolonie-Tech [F6] fehlt."
                : "Kolonieschiff [C]: Benötigt Raumhafen [K] & Raumfahrt-Tech [F6].";
            return false;
        }

        SpaceUnitState? unit = _campaign.LaunchColonyShip();
        if (unit is null)
        {
            message = "Start des Kolonieschiffs fehlgeschlagen.";
            return false;
        }

        message = $"Kolonieschiff #{unit.Id} im Orbit bereit!";
        return true;
    }

    public bool TryLaunchSensorBuoy(out string message)
    {
        if (!_campaign.CanLaunchSpaceUnit(SpaceUnitKind.SensorBuoy))
        {
            message = "Sensorboje: Benötigt Raumhafen [K] & ausreichend Ressourcen.";
            return false;
        }

        SpaceUnitState? unit = _campaign.LaunchSensorBuoy();
        if (unit is null)
        {
            message = "Start der Sensorboje fehlgeschlagen.";
            return false;
        }

        message = $"Sensorboje #{unit.Id} ausgesetzt!";
        return true;
    }

    public bool TryLaunchMiningVessel(out string message)
    {
        if (!_campaign.CanLaunchSpaceUnit(SpaceUnitKind.MiningVessel))
        {
            message = "Bergbauschiff: Benötigt Raumhafen [K] & ausreichend Ressourcen.";
            return false;
        }

        SpaceUnitState? unit = _campaign.LaunchMiningVessel();
        if (unit is null)
        {
            message = "Start des Bergbauschiffs fehlgeschlagen.";
            return false;
        }

        message = $"Bergbauschiff #{unit.Id} im Asteroidengürtel gestartet!";
        return true;
    }

    public bool TrySaveCampaign(string filePath, out string message)
    {
        try
        {
            CampaignSaveSnapshot saveSnap = CampaignSaveSnapshot.FromCampaign(_campaign);
            SaveService.SaveAsync(saveSnap, filePath).GetAwaiter().GetResult();
            message = $"Spielstand gespeichert (Runde {_campaign.TurnNumber}).";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            message = $"Speichern fehlgeschlagen: {ex.Message}";
            return false;
        }
    }

    public static bool TryLoadCampaign(
        string filePath,
        HardwareBudgetV2? budget,
        out CoreWorldAdapterV2? restored,
        out string message)
    {
        restored = null;
        try
        {
            CampaignSaveSnapshot snap = SaveService.LoadAsync(filePath).GetAwaiter().GetResult();
            MultiScaleCampaignSession session = RestoreService.RestoreSession(snap);
            restored = new CoreWorldAdapterV2(
                seed: session.WorldSeed,
                dimensions: session.PlanetDimensions,
                theme: WorldThemeV2.Earth,
                hardwareBudget: budget,
                restoredCampaign: session);
            message = $"Spielstand geladen (Runde {session.TurnNumber}).";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            message = $"Laden fehlgeschlagen: {ex.Message}";
            return false;
        }
    }

    public TileYieldInfoV2 GetTileYield(HexCoordV2 hex)
    {
        if (!TryResolveAxialIndex(ActiveSession.Dimensions, hex.ToCore(), out int idx, out HexCoord canonical))
        {
            return default;
        }

        TerrainKind terrain = _tileTerrains[idx];
        int food = terrain switch
        {
            TerrainKind.Grassland => 2,
            TerrainKind.Forest => 1,
            TerrainKind.Coast => 1,
            TerrainKind.Jungle => 1,
            _ => 0,
        };
        int mat = terrain switch
        {
            TerrainKind.Forest => 2,
            TerrainKind.Hills => 2,
            TerrainKind.Mountain => 1,
            TerrainKind.Tundra => 1,
            TerrainKind.Jungle => 1,
            _ => 0,
        };
        int energy = terrain is TerrainKind.Desert or TerrainKind.Hills ? 1 : 0;
        int credits = _riverTiles[idx] ? 1 : 0;

        TileResourceDeposit? dep = _resourceDeposits[idx];
        if (dep.HasValue)
        {
            AddDepositYield(dep.Value.Kind, dep.Value.YieldPerTurn, ref food, ref mat, ref energy, ref credits);
            if (dep.Value.SecondaryKind.HasValue && dep.Value.SecondaryYieldPerTurn > 0)
            {
                AddDepositYield(dep.Value.SecondaryKind.Value, dep.Value.SecondaryYieldPerTurn, ref food, ref mat, ref energy, ref credits);
            }
        }

        TileImprovementKind imp = ActiveSession.GetTileImprovement(canonical);
        switch (imp)
        {
            case TileImprovementKind.Farm: food += 2; break;
            case TileImprovementKind.Mine: mat += 2; break;
            case TileImprovementKind.Plantation: food += 1; credits += 2; break;
            case TileImprovementKind.OilWell: energy += 3; break;
            case TileImprovementKind.FishingBoats: food += 2; credits += 1; break;
        }

        return new TileYieldInfoV2(food, mat, energy, credits);
    }

    public static string GetGermanUnitName(UnitKind kind) => kind switch
    {
        UnitKind.Settler => "Siedler",
        UnitKind.Warrior => "Krieger",
        UnitKind.Scout => "Späher",
        UnitKind.RoadBuilder => "Straßenbauer",
        UnitKind.BorderGuard => "Grenzwache",
        UnitKind.ExplorerShip => "Forschungsschiff",
        UnitKind.Envoy => "Gesandter",
        UnitKind.SecretAgent => "Geheimagent",
        UnitKind.SecretPolice => "Geheimpolizei",
        UnitKind.ReconAirship => "Luftschiff",
        _ => kind.ToString(),
    };

    public static string GetGermanImprovementName(TileImprovementKind kind) => kind switch
    {
        TileImprovementKind.Farm => "Farm",
        TileImprovementKind.Mine => "Mine",
        TileImprovementKind.Plantation => "Plantage",
        TileImprovementKind.OilWell => "Ölquelle",
        TileImprovementKind.FishingBoats => "Fischerboote",
        _ => "Keine",
    };

    public static string GetGermanTerrainName(TerrainKind kind) => kind switch
    {
        TerrainKind.Grassland => "Grasland",
        TerrainKind.Forest => "Wald",
        TerrainKind.Hills => "Hügel",
        TerrainKind.Mountain => "Gebirge",
        TerrainKind.Desert => "Wüste",
        TerrainKind.Tundra => "Tundra",
        TerrainKind.Snow => "Schnee",
        TerrainKind.Coast => "Küste",
        TerrainKind.Ocean => "Ozean",
        TerrainKind.Jungle => "Dschungel",
        _ => kind.ToString(),
    };

    private static void AddDepositYield(ResourceKind kind, int amount, ref int food, ref int mat, ref int energy, ref int credits)
    {
        switch (kind)
        {
            case ResourceKind.Food: food += amount; break;
            case ResourceKind.Materials: mat += amount; break;
            case ResourceKind.Energy: energy += amount; break;
            case ResourceKind.Credits: credits += amount; break;
        }
    }

    private static string FormatCost(ResourceYield cost)
    {
        var parts = new List<string>(4);
        if (cost.Food > 0) parts.Add($"{cost.Food} Nahrung");
        if (cost.Materials > 0) parts.Add($"{cost.Materials} Mat");
        if (cost.Energy > 0) parts.Add($"{cost.Energy} Energie");
        if (cost.Credits > 0) parts.Add($"{cost.Credits} Cr");
        return parts.Count > 0 ? string.Join(", ", parts) : "Frei";
    }
}
