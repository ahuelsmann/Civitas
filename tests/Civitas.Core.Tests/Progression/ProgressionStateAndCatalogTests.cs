using Civitas.Core.Economy;
using Civitas.Core.Progression;
using NUnit.Framework;

namespace Civitas.Core.Tests.Progression;

[TestFixture]
internal sealed class ProgressionStateAndCatalogTests
{
    private static readonly string[] ExpectedBranchLockIds = ["c_b", "c_b_child"];
    private static readonly string[] ExpectedMissingPrereqIds = ["c_b"];
    private static readonly string[] ExpectedBlockerIds = ["c_a"];
    private static readonly string[] ExpectedSpaceportPlusFreeTradeUnlocks = [DefaultProgressionCatalog.OrbitalTradeNetworkNodeId];
    private static readonly string[] ExpectedMixedChainForbiddenIds = ["t_b", "c_c"];

    [Test]
    public void DefaultProgressionCatalogHasOpenTechAndExclusiveCultureAndLawForks()
    {
        ProgressionGraph graph = DefaultProgressionCatalog.CreateGraph();

        IReadOnlyList<ProgressionNode> techNodes = graph.GetNodesInTree(ProgressionTreeKind.Technology);
        IReadOnlyList<ProgressionNode> cultureNodes = graph.GetNodesInTree(ProgressionTreeKind.Culture);
        IReadOnlyList<ProgressionNode> lawNodes = graph.GetNodesInTree(ProgressionTreeKind.Laws);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(graph.Nodes, Has.Count.EqualTo(22));
            Assert.That(techNodes, Has.Count.EqualTo(14));
            Assert.That(cultureNodes, Has.Count.EqualTo(4));
            Assert.That(lawNodes, Has.Count.EqualTo(4));

            foreach (ProgressionNode tech in techNodes)
            {
                Assert.That(tech.ExclusiveBranchGroupId, Is.Null);
                Assert.That(tech.ExcludesNodeIds, Is.Empty);
            }

            foreach (ProgressionNode culture in cultureNodes)
            {
                Assert.That(culture.ExclusiveBranchGroupId, Is.Not.Null);
                Assert.That(graph.GetExclusivePeers(culture.Id), Has.Count.EqualTo(1));
            }

            foreach (ProgressionNode law in lawNodes)
            {
                Assert.That(law.ExclusiveBranchGroupId, Is.Not.Null);
                Assert.That(graph.GetExclusivePeers(law.Id), Has.Count.EqualTo(1));
            }

            Assert.That(
                graph.GetNodesInTree(ProgressionTreeKind.Technology, ProgressionEra.Ancient).Select(static n => n.Id),
                Is.EquivalentTo(new[]
                {
                    DefaultProgressionCatalog.FireNodeId,
                    DefaultProgressionCatalog.AgricultureNodeId,
                    DefaultProgressionCatalog.CartographyNodeId,
                    DefaultProgressionCatalog.WritingNodeId,
                    DefaultProgressionCatalog.BronzeWorkingNodeId,
                    DefaultProgressionCatalog.AstronomyNodeId,
                }));
            Assert.That(graph.GetNode(DefaultProgressionCatalog.FireNodeId).ResearchTurns, Is.EqualTo(5));
        }
    }

    [Test]
    public void ProgressionStateValidatesConstructorsPrerequisitesCreditsAndUnknownNodes()
    {
        ProgressionGraph graph = DefaultProgressionCatalog.CreateGraph();

        Assert.Throws<ArgumentNullException>(() => new ProgressionState(null!));
        Assert.Throws<ArgumentNullException>(() => new ProgressionState(graph, null!));

        var emptyStockState = new ProgressionState(graph);
        Assert.That(emptyStockState.UnlockedCount, Is.Zero);
        Assert.That(emptyStockState.UnlockedNodeIds, Is.Empty);
        Assert.That(emptyStockState.EvaluateNode(DefaultProgressionCatalog.FireNodeId), Is.EqualTo(ProgressionNodeStatus.InsufficientCredits));
        Assert.That(emptyStockState.EvaluateNode(DefaultProgressionCatalog.AgricultureNodeId), Is.EqualTo(ProgressionNodeStatus.LockedMissingPrerequisites));
        Assert.That(emptyStockState.EvaluateNode(DefaultProgressionCatalog.CartographyNodeId), Is.EqualTo(ProgressionNodeStatus.LockedMissingPrerequisites));
        Assert.That(emptyStockState.EvaluateNode(DefaultProgressionCatalog.WritingNodeId), Is.EqualTo(ProgressionNodeStatus.LockedMissingPrerequisites));
        Assert.That(emptyStockState.TryUnlock(DefaultProgressionCatalog.FireNodeId), Is.False);
        Assert.That(emptyStockState.TryUnlock(DefaultProgressionCatalog.AgricultureNodeId), Is.False);
        Assert.That(emptyStockState.TryUnlock("nonexistent_node"), Is.False);
        Assert.Throws<ArgumentException>(() => emptyStockState.TryUnlock(" "));
        Assert.Throws<ArgumentException>(() => emptyStockState.IsUnlocked(" "));

        var fundedStock = new ResourceStockpile(credits: 20);
        var state = new ProgressionState(graph, fundedStock);

        using (Assert.EnterMultipleScope())
        {
            // Fire must be unlocked before Agriculture and Cartography.
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.FireNodeId), Is.EqualTo(ProgressionNodeStatus.Available));
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.AgricultureNodeId), Is.EqualTo(ProgressionNodeStatus.LockedMissingPrerequisites));
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.CartographyNodeId), Is.EqualTo(ProgressionNodeStatus.LockedMissingPrerequisites));
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.AgricultureNodeId), Is.False);
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.CartographyNodeId), Is.False);
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.FireNodeId), Is.True);
            Assert.That(fundedStock.Get(ResourceKind.Credits), Is.EqualTo(15));

            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.AgricultureNodeId), Is.EqualTo(ProgressionNodeStatus.Available));
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
            Assert.That(fundedStock.Get(ResourceKind.Credits), Is.EqualTo(7));
            Assert.That(state.IsUnlocked(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
            Assert.That(state.UnlockedCount, Is.EqualTo(2));
            Assert.That(state.UnlockedNodeIds, Is.EqualTo(new[] { DefaultProgressionCatalog.FireNodeId, DefaultProgressionCatalog.AgricultureNodeId }));
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.AgricultureNodeId), Is.EqualTo(ProgressionNodeStatus.Unlocked));

            // Re-unlocking an already unlocked node fails without spending credits.
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.AgricultureNodeId), Is.False);
            Assert.That(fundedStock.Get(ResourceKind.Credits), Is.EqualTo(7));

            // Writing requires Agriculture (met), costs 12 Cr, only 7 Cr left -> InsufficientCredits.
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.WritingNodeId), Is.EqualTo(ProgressionNodeStatus.InsufficientCredits));
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.WritingNodeId), Is.False);

            // Adding credits allows unlocking Writing.
            fundedStock.Add(ResourceKind.Credits, 5);
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.WritingNodeId), Is.EqualTo(ProgressionNodeStatus.Available));
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.WritingNodeId), Is.True);
            Assert.That(fundedStock.Get(ResourceKind.Credits), Is.Zero);
        }
    }

    [Test]
    public void CultureAndLawsExclusiveForksEnforceBranchLocksAndCrossTreeConstraints()
    {
        ProgressionGraph graph = DefaultProgressionCatalog.CreateGraph();
        var stockpile = new ResourceStockpile(credits: 500);
        var state = new ProgressionState(graph, stockpile);

        // Preview Authoritarian Order before committing.
        ProgressionDecisionPreview authPreview = state.PreviewUnlock(DefaultProgressionCatalog.AuthoritarianOrderNodeId);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(authPreview.CanUnlock, Is.True);
            Assert.That(authPreview.CreditsAfterUnlock, Is.EqualTo(490));
            Assert.That(authPreview.DirectBranchLocks.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.CivicOpennessNodeId }));
            Assert.That(authPreview.CrossTreeForbiddenNodes.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.DecentralizedMeshNetworksNodeId }));
            Assert.That(authPreview.CrossTreeUnlockedNodes, Is.Empty);
            Assert.That(authPreview.CrossTreeConditionalNodes, Is.Empty);
            Assert.That(authPreview.MissingPrerequisites, Is.Empty);
            Assert.That(authPreview.BlockingUnlockedNodes, Is.Empty);
        }

        Assert.That(state.TryUnlock(DefaultProgressionCatalog.AuthoritarianOrderNodeId), Is.True);

        // Advance Tech to Orbital Mechanics + Spaceport Engineering.
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.FireNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.CartographyNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.WritingNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.BronzeWorkingNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.AstronomyNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.OrbitalMechanicsNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.SpaceportEngineeringNodeId), Is.True);

        // Preview State Customs Monopoly before committing: Orbital Mechanics is already met, so Automated Surveillance Grid is directly unlocked!
        ProgressionDecisionPreview customsPreview = state.PreviewUnlock(DefaultProgressionCatalog.StateCustomsMonopolyNodeId);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(customsPreview.CanUnlock, Is.True);
            Assert.That(customsPreview.DirectBranchLocks.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.FreeTradeCharterNodeId }));
            Assert.That(customsPreview.CrossTreeForbiddenNodes.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.OrbitalTradeNetworkNodeId }));
            Assert.That(customsPreview.CrossTreeUnlockedNodes.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.AutomatedSurveillanceGridNodeId }));
            Assert.That(customsPreview.CrossTreeConditionalNodes, Is.Empty);
        }

        Assert.That(state.TryUnlock(DefaultProgressionCatalog.StateCustomsMonopolyNodeId), Is.True);

        using (Assert.EnterMultipleScope())
        {
            // Exclusive branch peer & cross-tree dependent are permanently forbidden and cannot be unlocked.
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.CivicOpennessNodeId), Is.EqualTo(ProgressionNodeStatus.ForbiddenByExclusiveBranch));
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.DecentralizedMeshNetworksNodeId), Is.EqualTo(ProgressionNodeStatus.ForbiddenByCrossTreeConstraint));
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.FreeTradeCharterNodeId), Is.EqualTo(ProgressionNodeStatus.ForbiddenByExclusiveBranch));
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.OrbitalTradeNetworkNodeId), Is.EqualTo(ProgressionNodeStatus.ForbiddenByCrossTreeConstraint));
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.AutomatedSurveillanceGridNodeId), Is.EqualTo(ProgressionNodeStatus.Available));

            int creditsBeforeBlockedAttempts = stockpile.Get(ResourceKind.Credits);
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.CivicOpennessNodeId), Is.False);
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.DecentralizedMeshNetworksNodeId), Is.False);
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.FreeTradeCharterNodeId), Is.False);
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.OrbitalTradeNetworkNodeId), Is.False);
            Assert.That(stockpile.Get(ResourceKind.Credits), Is.EqualTo(creditsBeforeBlockedAttempts));

            // Preview on a forbidden node exposes BlockingUnlockedNodes and produces no new locks.
            ProgressionDecisionPreview forbiddenTechPreview = state.PreviewUnlock(DefaultProgressionCatalog.OrbitalTradeNetworkNodeId);
            Assert.That(forbiddenTechPreview.CanUnlock, Is.False);
            Assert.That(forbiddenTechPreview.DirectBranchLocks, Is.Empty);
            Assert.That(forbiddenTechPreview.CrossTreeForbiddenNodes, Is.Empty);
            Assert.That(forbiddenTechPreview.CrossTreeUnlockedNodes, Is.Empty);
            Assert.That(forbiddenTechPreview.CrossTreeConditionalNodes, Is.Empty);
            Assert.That(forbiddenTechPreview.BlockingUnlockedNodes.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.StateCustomsMonopolyNodeId }));

            ProgressionDecisionPreview unlockedPreview = state.PreviewUnlock(DefaultProgressionCatalog.AuthoritarianOrderNodeId);
            Assert.That(unlockedPreview.Status, Is.EqualTo(ProgressionNodeStatus.Unlocked));
            Assert.That(unlockedPreview.CanUnlock, Is.False);
            Assert.That(unlockedPreview.CreditsAfterUnlock, Is.EqualTo(stockpile.Get(ResourceKind.Credits)));
            Assert.That(unlockedPreview.DirectBranchLocks, Is.Empty);
        }

        Assert.That(state.TryUnlock(DefaultProgressionCatalog.AutomatedSurveillanceGridNodeId), Is.True);
    }

    [Test]
    public void CrossTreeConstraintsCannotBeBypassedByReverseUnlockOrder()
    {
        ProgressionGraph graph = DefaultProgressionCatalog.CreateGraph();
        var state = new ProgressionState(graph, new ResourceStockpile(credits: 500));

        // Research Open Tech path first (without touching Culture yet).
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.FireNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.CartographyNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.WritingNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.BronzeWorkingNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.AstronomyNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.OrbitalMechanicsNodeId), Is.True);

        // Preview Decentralized Mesh Networks before unlocking: warns that Authoritarian Order will be forbidden!
        ProgressionDecisionPreview meshPreview = state.PreviewUnlock(DefaultProgressionCatalog.DecentralizedMeshNetworksNodeId);
        Assert.That(meshPreview.CrossTreeForbiddenNodes.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.AuthoritarianOrderNodeId }));

        Assert.That(state.TryUnlock(DefaultProgressionCatalog.DecentralizedMeshNetworksNodeId), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.AuthoritarianOrderNodeId), Is.EqualTo(ProgressionNodeStatus.ForbiddenByCrossTreeConstraint));
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.AuthoritarianOrderNodeId), Is.False);
            Assert.That(state.EvaluateNode(DefaultProgressionCatalog.CivicOpennessNodeId), Is.EqualTo(ProgressionNodeStatus.Available));
            Assert.That(state.TryUnlock(DefaultProgressionCatalog.CivicOpennessNodeId), Is.True);

            ProgressionDecisionPreview authBlockedPreview = state.PreviewUnlock(DefaultProgressionCatalog.AuthoritarianOrderNodeId);
            Assert.That(
                authBlockedPreview.BlockingUnlockedNodes.Select(static n => n.Id),
                Is.EquivalentTo(new[]
                {
                    DefaultProgressionCatalog.DecentralizedMeshNetworksNodeId,
                    DefaultProgressionCatalog.CivicOpennessNodeId,
                }));
        }
    }

    [Test]
    public void FreeTradeDistinguishesConditionalPathBeforeSpaceportFromImmediateUnlockAfterSpaceport()
    {
        ProgressionGraph graph = DefaultProgressionCatalog.CreateGraph();
        var state = new ProgressionState(graph, new ResourceStockpile(credits: 1000));

        // Unlock Ancient prerequisites up to Astronomy (Spaceport Engineering is NOT unlocked yet).
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.FireNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.AgricultureNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.CartographyNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.WritingNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.BronzeWorkingNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.AstronomyNodeId), Is.True);

        // Before Spaceport Engineering is unlocked, Orbital Trade Network is a conditional cross-tree path, NOT immediately unlocked!
        ProgressionDecisionPreview beforeSpaceport = state.PreviewUnlock(DefaultProgressionCatalog.FreeTradeCharterNodeId);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(beforeSpaceport.DirectBranchLocks.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.StateCustomsMonopolyNodeId }));
            Assert.That(beforeSpaceport.CrossTreeForbiddenNodes.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.AutomatedSurveillanceGridNodeId }));
            Assert.That(beforeSpaceport.CrossTreeUnlockedNodes, Is.Empty);
            Assert.That(beforeSpaceport.CrossTreeConditionalNodes.Select(static n => n.Id), Is.EqualTo(ExpectedSpaceportPlusFreeTradeUnlocks));
        }

        // Now unlock Orbital Mechanics + Spaceport Engineering first; then preview Free Trade Charter again.
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.OrbitalMechanicsNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.SpaceportEngineeringNodeId), Is.True);

        ProgressionDecisionPreview afterSpaceport = state.PreviewUnlock(DefaultProgressionCatalog.FreeTradeCharterNodeId);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(afterSpaceport.CrossTreeUnlockedNodes.Select(static n => n.Id), Is.EqualTo(ExpectedSpaceportPlusFreeTradeUnlocks));
            Assert.That(afterSpaceport.CrossTreeConditionalNodes, Is.Empty);
        }

        Assert.That(state.TryUnlock(DefaultProgressionCatalog.FreeTradeCharterNodeId), Is.True);
        Assert.That(state.EvaluateNode(DefaultProgressionCatalog.OrbitalTradeNetworkNodeId), Is.EqualTo(ProgressionNodeStatus.Available));
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.OrbitalTradeNetworkNodeId), Is.True);

        // Space Age: Cosmopolitan Federation forbids Imperial Centralization while allowing Autonomous Colonies.
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.FusionPropulsionNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.ColonyShipsNodeId), Is.True);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.JumpGatePhysicsNodeId), Is.True);

        ProgressionDecisionPreview fedPreview = state.PreviewUnlock(DefaultProgressionCatalog.CosmopolitanFederationNodeId);
        Assert.That(fedPreview.DirectBranchLocks.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.TerranSupremacyNodeId }));
        Assert.That(fedPreview.CrossTreeForbiddenNodes.Select(static n => n.Id), Is.EqualTo(new[] { DefaultProgressionCatalog.ImperialCentralizationNodeId }));

        Assert.That(state.TryUnlock(DefaultProgressionCatalog.CosmopolitanFederationNodeId), Is.True);
        Assert.That(state.EvaluateNode(DefaultProgressionCatalog.ImperialCentralizationNodeId), Is.EqualTo(ProgressionNodeStatus.ForbiddenByCrossTreeConstraint));
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.ImperialCentralizationNodeId), Is.False);
        Assert.That(state.TryUnlock(DefaultProgressionCatalog.AutonomousColoniesNodeId), Is.True);
    }

    [Test]
    public void SameTreeDependentOfLockedBranchBecomesForbiddenByExclusiveBranch()
    {
        var graph = new ProgressionGraph(
        [
            new ProgressionNode("c_a", "Culture A", ProgressionTreeKind.Culture, ProgressionEra.Ancient, 0, "A", exclusiveBranchGroupId: "fork"),
            new ProgressionNode("c_b", "Culture B", ProgressionTreeKind.Culture, ProgressionEra.Ancient, 0, "B", exclusiveBranchGroupId: "fork"),
            new ProgressionNode("c_b_child", "Culture B II", ProgressionTreeKind.Culture, ProgressionEra.Space, 0, "B2", requiresNodeIds: ["c_b"]),
        ]);

        var state = new ProgressionState(graph);
        ProgressionDecisionPreview previewA = state.PreviewUnlock("c_a");
        Assert.That(previewA.DirectBranchLocks.Select(static n => n.Id), Is.EqualTo(ExpectedBranchLockIds));
        Assert.That(previewA.CrossTreeForbiddenNodes, Is.Empty);

        Assert.That(state.TryUnlock("c_a"), Is.True);
        Assert.That(state.EvaluateNode("c_b"), Is.EqualTo(ProgressionNodeStatus.ForbiddenByExclusiveBranch));
        Assert.That(state.EvaluateNode("c_b_child"), Is.EqualTo(ProgressionNodeStatus.ForbiddenByExclusiveBranch));
        Assert.That(state.TryUnlock("c_b_child"), Is.False);

        ProgressionDecisionPreview childPreview = state.PreviewUnlock("c_b_child");
        Assert.That(childPreview.MissingPrerequisites.Select(static n => n.Id), Is.EqualTo(ExpectedMissingPrereqIds));
        Assert.That(childPreview.BlockingUnlockedNodes.Select(static n => n.Id), Is.EqualTo(ExpectedBlockerIds));
    }

    [Test]
    public void MixedTreeCrossTreeProhibitionChainIsClassifiedAsCrossTreeForbiddenAndEvaluatesDiamondsLinearly()
    {
        // Regression for Codex Medium #1: Culture A forbids Tech B, Culture C requires Tech B.
        // Previewing Culture A must classify Culture C under CrossTreeForbiddenNodes (NOT DirectBranchLocks).
        var mixedNodes = new List<ProgressionNode>
        {
            new("c_a", "Culture A", ProgressionTreeKind.Culture, ProgressionEra.Ancient, 0, "Forbids Tech B"),
            new("t_b", "Tech B", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "Forbidden by Culture A", forbiddenByNodeIds: ["c_a"]),
            new("c_c", "Culture C", ProgressionTreeKind.Culture, ProgressionEra.Space, 0, "Requires Tech B", requiresNodeIds: ["t_b"]),
        };

        // Also build a 40-layer diamond DAG (80 nodes) to verify memoized linear evaluation without exponential blowup.
        mixedNodes.Add(new ProgressionNode("d0_a", "D0 A", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "Root A"));
        mixedNodes.Add(new ProgressionNode("d0_b", "D0 B", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "Root B"));
        for (int layer = 1; layer <= 30; layer++)
        {
            string prevA = $"d{layer - 1}_a";
            string prevB = $"d{layer - 1}_b";
            mixedNodes.Add(new ProgressionNode($"d{layer}_a", $"D{layer} A", ProgressionTreeKind.Technology, ProgressionEra.Space, 0, "Diamond A", requiresNodeIds: [prevA, prevB]));
            mixedNodes.Add(new ProgressionNode($"d{layer}_b", $"D{layer} B", ProgressionTreeKind.Technology, ProgressionEra.Space, 0, "Diamond B", requiresNodeIds: [prevA, prevB]));
        }

        var graph = new ProgressionGraph(mixedNodes);
        var state = new ProgressionState(graph);

        ProgressionDecisionPreview previewA = state.PreviewUnlock("c_a");
        using (Assert.EnterMultipleScope())
        {
            Assert.That(previewA.DirectBranchLocks, Is.Empty);
            Assert.That(previewA.CrossTreeForbiddenNodes.Select(static n => n.Id), Is.EqualTo(ExpectedMixedChainForbiddenIds));
        }

        Assert.That(state.TryUnlock("c_a"), Is.True);
        Assert.That(state.EvaluateNode("t_b"), Is.EqualTo(ProgressionNodeStatus.ForbiddenByCrossTreeConstraint));
        Assert.That(state.EvaluateNode("c_c"), Is.EqualTo(ProgressionNodeStatus.ForbiddenByCrossTreeConstraint));
        Assert.That(state.EvaluateNode("d30_a"), Is.EqualTo(ProgressionNodeStatus.LockedMissingPrerequisites));
        Assert.That(state.PreviewUnlock("d30_a").MissingPrerequisites, Has.Count.EqualTo(2));
    }
}
