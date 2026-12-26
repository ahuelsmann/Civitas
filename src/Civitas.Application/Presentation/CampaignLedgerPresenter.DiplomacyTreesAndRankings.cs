using System.Globalization;
using System.Text;
using Civitas.Application.Localization;
using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class CampaignLedgerPresenter
{
    private static List<LedgerRowViewModel> BuildDiplomacyRows(MultiScaleCampaignSession campaign)
    {
        PlanetTurnSession session = campaign.ActivePlanetSession;
        IReadOnlyList<RivalNationLedgerSnapshot> rivals = session.GetRivalLedgerSnapshots();
        int contactedCount = 0;
        foreach (RivalNationLedgerSnapshot rival in rivals)
        {
            if (rival.IsContacted)
            {
                contactedCount++;
            }
        }

        var entries = new List<LedgerRowViewModel>(rivals.Count + 2)
        {
            new(
                "Sovereign",
                "Player Polity (Terran Pioneers)",
                "Active",
                string.Create(CultureInfo.InvariantCulture, $"Ancient Era  |  Turn {session.TurnNumber}  |  Seed {campaign.WorldSeed}")),
            new(
                "Envoys",
                "Simulated Rival Polities",
                string.Create(CultureInfo.InvariantCulture, $"{contactedCount}/{rivals.Count} Contacted"),
                "Impersonal state diplomacy driven by border proximity, crossing tariffs, and strategy weights."),
        };

        foreach (RivalNationLedgerSnapshot rival in rivals)
        {
            if (!rival.IsContacted)
            {
                entries.Add(new LedgerRowViewModel(
                    "Uncharted Polity",
                    "Unknown Civilization",
                    "Unexplored Fog",
                    "Beyond explored frontier — dispatch Settler to establish diplomatic contact."));
                continue;
            }

            string stanceText = rival.RelationWithPlayer.Stance.GetDisplayName();
            string scoreText = rival.RelationWithPlayer.RelationScore >= 0
                ? string.Create(CultureInfo.InvariantCulture, $"+{rival.RelationWithPlayer.RelationScore}")
                : rival.RelationWithPlayer.RelationScore.ToString(CultureInfo.InvariantCulture);
            string location = rival.RevealedCityCoords.Count > 0
                ? FormatOffset(rival.RevealedCityCoords[0].ToOffset().Column, rival.RevealedCityCoords[0].ToOffset().Row)
                : rival.RevealedCampCoords.Count > 0
                    ? FormatOffset(rival.RevealedCampCoords[0].ToOffset().Column, rival.RevealedCampCoords[0].ToOffset().Row)
                    : rival.VisibleSettlerCoord is { } unitCoord
                        ? FormatOffset(unitCoord.ToOffset().Column, unitCoord.ToOffset().Row)
                        : "Contacted";

            string crossingText = rival.CrossingRegime?.ToString() ?? "Unknown";
            entries.Add(new LedgerRowViewModel(
                string.Create(CultureInfo.InvariantCulture, $"State ({rival.Strategy.GetDisplayName()})"),
                rival.Name,
                location,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Stance: {stanceText} ({scoreText})  |  Crossing: {crossingText}  |  Sites: {rival.RevealedSettlementCount}  |  {rival.LastActionSummary}")));
        }

        return entries;
    }

    private List<LedgerRowViewModel> BuildTreesRows(MultiScaleCampaignSession campaign)
    {
        ProgressionState progression = campaign.ActivePlanetSession.Progression;
        var entries = new List<LedgerRowViewModel>(progression.Graph.Nodes.Count);

        foreach (ProgressionTreeKind tree in ProgressionTreeKindExtensions.All)
        {
            foreach (ProgressionEra era in ProgressionEraExtensions.All)
            {
                IReadOnlyList<ProgressionNode> nodes = progression.Graph.GetNodesInTree(tree, era);
                foreach (ProgressionNode node in nodes)
                {
                    ProgressionDecisionPreview preview = progression.PreviewUnlock(node.Id);
                    string category = string.Create(
                        CultureInfo.InvariantCulture,
                        $"{tree.GetDisplayName()} · {era.GetDisplayName()}");
                    string forkTag = node.ExclusiveBranchGroupId is null ? string.Empty : " [Fork]";
                    string item = string.Create(
                        CultureInfo.InvariantCulture,
                        $"{_localization.GetProgressionNodeName(node)}{forkTag} ({node.CreditCost} Cr)");
                    string badge = string.Create(
                        CultureInfo.InvariantCulture,
                        $"[{preview.Status.GetBadgeLabel()}]");

                    string details = FormatProgressionDetails(progression, node, preview);
                    entries.Add(new LedgerRowViewModel(
                        category,
                        item,
                        badge,
                        details,
                        ProgressionNodeId: node.Id,
                        NodeStatus: preview.Status));
                }
            }
        }

        return entries;
    }

    private List<LedgerRowViewModel> BuildRankingsRows(MultiScaleCampaignSession campaign)
    {
        PlanetTurnSession session = campaign.ActivePlanetSession;
        HexMapDimensions planetDimensions = session.Dimensions;
        StarSystemTurnSession starSystemSession = campaign.ActiveStarSystemSession;
        StarSystemMap starSystemMap = starSystemSession.Map;
        GalaxyMap galaxyMap = campaign.GalaxySession.Map;

        int visible = session.Fog.CountStates(VisibilityState.Visible);
        int explored = session.Fog.CountStates(VisibilityState.Explored);
        int revealed = visible + explored;
        int camps = session.CountSettlements(SettlementStage.PioneerCamp) + session.CountSettlements(SettlementStage.Outpost);
        int cities = session.CountSettlements(SettlementStage.City);
        CampaignEconomySnapshot eco = ComputeEconomy(campaign);
        ResourceYield yield = eco.YieldPerTurn;
        long totalPlanetary = (long)yield.Food + yield.Materials + yield.Energy + yield.Credits;
        int starVisible = starSystemMap.Fog.CountStates(VisibilityState.Visible);
        int galaxyVisible = galaxyMap.Fog.CountStates(VisibilityState.Visible);

        int visibleBorders = CountRevealedBorderTiles(planetDimensions, session.Fog, session.BorderGrid);
        var entries = new List<LedgerRowViewModel>
        {
            new("Territorial", "Planetary Footprint", string.Create(CultureInfo.InvariantCulture, $"{revealed}/{planetDimensions.TotalTiles} Hexes"), string.Create(CultureInfo.InvariantCulture, $"{visible} Active Vision  |  {visibleBorders} Revealed Border Tiles")),
            new("Civic", "Settlements Founded", string.Create(CultureInfo.InvariantCulture, $"{camps + cities} Total"), string.Create(CultureInfo.InvariantCulture, $"{camps} Pioneer Camp(s)  |  {cities} Ancient City(s)")),
            new("Economic", "Planetary Net Output", string.Create(CultureInfo.InvariantCulture, $"+{totalPlanetary} / Turn"), string.Create(CultureInfo.InvariantCulture, $"Food +{yield.Food}  |  Mat +{yield.Materials}  |  Eng +{yield.Energy}  |  Cr +{yield.Credits}")),
            new("Exploration", "Multi-Scale Reach", "3 Scales", string.Create(CultureInfo.InvariantCulture, $"{campaign.ActivePlanetDescriptor.Name} {revealed}  |  Star System {starVisible}  |  Galaxy {galaxyVisible}  |  Colonies {starSystemSession.ColonizedPlanets.Count}")),
            new("Scientific", "Research Discipline", "Active", string.Create(CultureInfo.InvariantCulture, $"Spaceport: {(session.HasSpaceport ? "Operational" : "Not Built")}  |  Turn {session.TurnNumber}")),
            new("Intelligence", "Signals & Dossiers", "Active", "Fog-of-War isolation enforced across all simulated polities."),
        };

        foreach (RivalNationLedgerSnapshot rival in session.GetRivalLedgerSnapshots())
        {
            if (!rival.IsContacted)
            {
                entries.Add(new LedgerRowViewModel("Rival Polity", "Uncharted State", "Unexplored", "Shrouded in Fog — unknown standings."));
                continue;
            }

            entries.Add(new LedgerRowViewModel(
                "Rival Polity",
                rival.Name,
                string.Create(CultureInfo.InvariantCulture, $"{rival.RevealedSettlementCount} Site(s)"),
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{rival.Strategy.GetDisplayName()}  |  {rival.RelationWithPlayer.Stance.GetDisplayName()} ({rival.RelationWithPlayer.RelationScore})  |  Borders: {rival.RevealedBorderCount}")));
        }

        return entries;
    }

    private string FormatProgressionDetails(
        ProgressionState progression,
        ProgressionNode node,
        ProgressionDecisionPreview preview)
    {
        var sb = new StringBuilder();

        if (preview.DirectBranchLocks.Count > 0)
        {
            sb.Append("Locks Branch: ");
            AppendNodeNames(sb, preview.DirectBranchLocks);
            sb.Append("  |  ");
        }

        if (preview.CrossTreeForbiddenNodes.Count > 0)
        {
            sb.Append("Cross-Tree Forbids: ");
            AppendNodeNames(sb, preview.CrossTreeForbiddenNodes);
            sb.Append("  |  ");
        }

        if (preview.CrossTreeUnlockedNodes.Count > 0)
        {
            AppendSplitCrossTreeUnlocks(sb, preview.CrossTreeUnlockedNodes, preview.CreditsAfterUnlock, "  |  ");
        }

        if (preview.CrossTreeConditionalNodes.Count > 0)
        {
            sb.Append("Cross-Tree Path: ");
            AppendConditionalCrossTreeNodes(sb, progression, node.Id, preview.CrossTreeConditionalNodes);
            sb.Append("  |  ");
        }

        if (preview.BlockingUnlockedNodes.Count > 0)
        {
            sb.Append("Blocked By: ");
            AppendNodeNames(sb, preview.BlockingUnlockedNodes);
            sb.Append("  |  ");
        }
        else if (preview.MissingPrerequisites.Count > 0)
        {
            sb.Append("Needs: ");
            AppendNodeNames(sb, preview.MissingPrerequisites);
            sb.Append("  |  ");
        }

        sb.Append(_localization.GetProgressionNodeSummary(node));
        return sb.ToString();
    }

    private void AppendSplitCrossTreeUnlocks(
        StringBuilder sb,
        IReadOnlyList<ProgressionNode> nodes,
        int creditsAfterUnlock,
        string separator)
    {
        var affordable = new List<ProgressionNode>();
        var creditGated = new List<ProgressionNode>();
        for (int i = 0; i < nodes.Count; i++)
        {
            ProgressionNode candidate = nodes[i];
            if (creditsAfterUnlock >= candidate.CreditCost)
            {
                affordable.Add(candidate);
            }
            else
            {
                creditGated.Add(candidate);
            }
        }

        if (affordable.Count > 0)
        {
            sb.Append("Cross-Tree Unlocks Now: ");
            AppendNodeNames(sb, affordable);
            sb.Append(separator);
        }

        if (creditGated.Count > 0)
        {
            sb.Append("Cross-Tree Credit-Locked: ");
            for (int i = 0; i < creditGated.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                ProgressionNode candidate = creditGated[i];
                sb.Append(string.Create(CultureInfo.InvariantCulture, $"{_localization.GetProgressionNodeName(candidate)} (needs {candidate.CreditCost} Cr)"));
            }

            sb.Append(separator);
        }
    }

    private void AppendConditionalCrossTreeNodes(
        StringBuilder sb,
        ProgressionState progression,
        string sourceNodeId,
        IReadOnlyList<ProgressionNode> nodes)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (i > 0)
            {
                sb.Append("; ");
            }

            ProgressionNode candidate = nodes[i];
            sb.Append(_localization.GetProgressionNodeName(candidate));
            sb.Append(" (also needs ");
            bool firstReq = true;
            foreach (string reqId in candidate.RequiresNodeIds)
            {
                if (string.Equals(reqId, sourceNodeId, StringComparison.Ordinal) || progression.IsUnlocked(reqId))
                {
                    continue;
                }

                if (!firstReq)
                {
                    sb.Append(", ");
                }

                sb.Append(_localization.GetProgressionNodeName(progression.Graph.GetNode(reqId)));
                firstReq = false;
            }

            sb.Append(')');
        }
    }

    private void AppendNodeNames(StringBuilder sb, IReadOnlyList<ProgressionNode> nodes)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            sb.Append(_localization.GetProgressionNodeName(nodes[i]));
        }
    }
}
