using Civitas.Core.Progression;
using NUnit.Framework;

namespace Civitas.Core.Tests.Progression;

[TestFixture]
internal sealed class ProgressionGraphTests
{
    private static readonly string[] ExpectedRequiresIds = ["req_1", "req_2"];
    private static readonly string[] ExpectedExcludesIds = ["exc_1"];
    private static readonly string[] ExpectedForbiddenByIds = ["forb_1", "forb_2"];
    private static ProgressionNode MakeNode(
        string id,
        ProgressionTreeKind tree = ProgressionTreeKind.Technology,
        ProgressionEra era = ProgressionEra.Ancient,
        int creditCost = 10,
        string? exclusiveGroupId = null,
        IEnumerable<string>? requires = null,
        IEnumerable<string>? excludes = null,
        IEnumerable<string>? forbiddenBy = null) =>
        new(
            id: id,
            name: id,
            tree: tree,
            era: era,
            creditCost: creditCost,
            summary: $"Summary for {id}",
            exclusiveBranchGroupId: exclusiveGroupId,
            requiresNodeIds: requires,
            excludesNodeIds: excludes,
            forbiddenByNodeIds: forbiddenBy);

    [Test]
    public void EnumsExposeOrderedValuesDisplayNamesAndRejectUndefinedValues()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ProgressionTreeKindExtensions.All, Is.EqualTo(new[]
            {
                ProgressionTreeKind.Technology,
                ProgressionTreeKind.Culture,
                ProgressionTreeKind.Laws,
            }));
            Assert.That(ProgressionTreeKind.Technology.GetDisplayName(), Is.EqualTo("Technology"));
            Assert.That(ProgressionTreeKind.Culture.GetDisplayName(), Is.EqualTo("Culture"));
            Assert.That(ProgressionTreeKind.Laws.GetDisplayName(), Is.EqualTo("Laws"));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((ProgressionTreeKind)99).GetDisplayName());

            Assert.That(ProgressionEraExtensions.All, Is.EqualTo(new[]
            {
                ProgressionEra.Ancient,
                ProgressionEra.Space,
            }));
            Assert.That(ProgressionEra.Ancient.GetDisplayName(), Is.EqualTo("Ancient"));
            Assert.That(ProgressionEra.Space.GetDisplayName(), Is.EqualTo("Space"));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((ProgressionEra)99).GetDisplayName());

            Assert.That(ProgressionNodeStatus.Unlocked.IsForbidden(), Is.False);
            Assert.That(ProgressionNodeStatus.Available.IsForbidden(), Is.False);
            Assert.That(ProgressionNodeStatus.LockedMissingPrerequisites.IsForbidden(), Is.False);
            Assert.That(ProgressionNodeStatus.InsufficientCredits.IsForbidden(), Is.False);
            Assert.That(ProgressionNodeStatus.ForbiddenByExclusiveBranch.IsForbidden(), Is.True);
            Assert.That(ProgressionNodeStatus.ForbiddenByCrossTreeConstraint.IsForbidden(), Is.True);

            Assert.That(ProgressionNodeStatus.Unlocked.GetBadgeLabel(), Is.EqualTo("UNLOCKED"));
            Assert.That(ProgressionNodeStatus.Available.GetBadgeLabel(), Is.EqualTo("AVAILABLE"));
            Assert.That(ProgressionNodeStatus.LockedMissingPrerequisites.GetBadgeLabel(), Is.EqualTo("LOCKED · PREREQ"));
            Assert.That(ProgressionNodeStatus.ForbiddenByExclusiveBranch.GetBadgeLabel(), Is.EqualTo("FORBIDDEN · BRANCH"));
            Assert.That(ProgressionNodeStatus.ForbiddenByCrossTreeConstraint.GetBadgeLabel(), Is.EqualTo("FORBIDDEN · CROSS-TREE"));
            Assert.That(ProgressionNodeStatus.InsufficientCredits.GetBadgeLabel(), Is.EqualTo("LOCKED · CREDITS"));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((ProgressionNodeStatus)99).GetBadgeLabel());
        }
    }

    [Test]
    public void ProgressionNodeValidatesInputsNormalizesReferencesAndDeduplicatesOrder()
    {
        var node = new ProgressionNode(
            id: "node_a",
            name: "Node A",
            tree: ProgressionTreeKind.Culture,
            era: ProgressionEra.Space,
            creditCost: 0,
            summary: "Test summary",
            exclusiveBranchGroupId: "group_1",
            requiresNodeIds: ["req_1", "req_2", "req_1"],
            excludesNodeIds: ["exc_1", "exc_1"],
            forbiddenByNodeIds: ["forb_1", "forb_2", "forb_1"]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(node.Id, Is.EqualTo("node_a"));
            Assert.That(node.Name, Is.EqualTo("Node A"));
            Assert.That(node.Tree, Is.EqualTo(ProgressionTreeKind.Culture));
            Assert.That(node.Era, Is.EqualTo(ProgressionEra.Space));
            Assert.That(node.CreditCost, Is.Zero);
            Assert.That(node.Summary, Is.EqualTo("Test summary"));
            Assert.That(node.ExclusiveBranchGroupId, Is.EqualTo("group_1"));
            Assert.That(node.RequiresNodeIds, Is.EqualTo(ExpectedRequiresIds));
            Assert.That(node.ExcludesNodeIds, Is.EqualTo(ExpectedExcludesIds));
            Assert.That(node.ForbiddenByNodeIds, Is.EqualTo(ExpectedForbiddenByIds));

            var empty = MakeNode("empty");
            Assert.That(empty.RequiresNodeIds, Is.Empty);
            Assert.That(empty.ExcludesNodeIds, Is.Empty);
            Assert.That(empty.ForbiddenByNodeIds, Is.Empty);
            Assert.That(empty.ExclusiveBranchGroupId, Is.Null);

            var emptyListPassed = new ProgressionNode(
                id: "empty_lists",
                name: "Empty Lists",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Ancient,
                creditCost: 5,
                summary: "Empty lists",
                requiresNodeIds: [],
                excludesNodeIds: [],
                forbiddenByNodeIds: []);
            Assert.That(emptyListPassed.RequiresNodeIds, Is.Empty);
            Assert.That(emptyListPassed.ExcludesNodeIds, Is.Empty);
            Assert.That(emptyListPassed.ForbiddenByNodeIds, Is.Empty);

            Assert.Throws<ArgumentNullException>(() => new ProgressionNode(null!, "N", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "S"));
            Assert.Throws<ArgumentException>(() => new ProgressionNode(" ", "N", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "S"));
            Assert.Throws<ArgumentNullException>(() => new ProgressionNode("id", null!, ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "S"));
            Assert.Throws<ArgumentException>(() => new ProgressionNode("id", " ", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "S"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ProgressionNode("id", "N", (ProgressionTreeKind)99, ProgressionEra.Ancient, 0, "S"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ProgressionNode("id", "N", ProgressionTreeKind.Technology, (ProgressionEra)99, 0, "S"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ProgressionNode("id", "N", ProgressionTreeKind.Technology, ProgressionEra.Ancient, -1, "S"));
            Assert.Throws<ArgumentNullException>(() => new ProgressionNode("id", "N", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, null!));
            Assert.Throws<ArgumentException>(() => new ProgressionNode("id", "N", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, " "));
            Assert.Throws<ArgumentException>(() => new ProgressionNode("id", "N", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "S", exclusiveBranchGroupId: " "));
            Assert.Throws<ArgumentException>(() => new ProgressionNode("id", "N", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "S", requiresNodeIds: [" "]));
            Assert.Throws<ArgumentException>(() => new ProgressionNode("id", "N", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "S", excludesNodeIds: [null!]));
            Assert.Throws<ArgumentException>(() => new ProgressionNode("id", "N", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 0, "S", forbiddenByNodeIds: [""]));
        }
    }

    [Test]
    public void ProgressionGraphRejectsNullsDuplicatesUnknownRefsSelfRefsCyclesAndAsymmetry()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => new ProgressionGraph(null!));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([null!]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([MakeNode("dup"), MakeNode("dup")]));

            // Self-references
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([MakeNode("a", requires: ["a"])]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([MakeNode("a", tree: ProgressionTreeKind.Culture, excludes: ["a"])]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([MakeNode("a", forbiddenBy: ["a"])]));

            // Unknown references
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([MakeNode("a", requires: ["missing"])]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([MakeNode("a", tree: ProgressionTreeKind.Culture, excludes: ["missing"])]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([MakeNode("a", forbiddenBy: ["missing"])]));

            // Cross-tree ExcludesNodeIds & same-tree ForbiddenByNodeIds
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("c", tree: ProgressionTreeKind.Culture, excludes: ["l"]),
                MakeNode("l", tree: ProgressionTreeKind.Laws, excludes: ["c"]),
            ]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("t1", tree: ProgressionTreeKind.Technology),
                MakeNode("t2", tree: ProgressionTreeKind.Technology, forbiddenBy: ["t1"]),
            ]));

            // Asymmetric ExcludesNodeIds
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("c1", tree: ProgressionTreeKind.Culture, excludes: ["c2"]),
                MakeNode("c2", tree: ProgressionTreeKind.Culture),
            ]));

            // ExclusiveBranchGroupId consistency checks
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("solo", tree: ProgressionTreeKind.Culture, exclusiveGroupId: "solo_group"),
            ]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("c1", tree: ProgressionTreeKind.Culture, exclusiveGroupId: "mixed_group"),
                MakeNode("l1", tree: ProgressionTreeKind.Laws, exclusiveGroupId: "mixed_group"),
            ]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("c1", tree: ProgressionTreeKind.Culture, exclusiveGroupId: "g1", excludes: ["c3"]),
                MakeNode("c2", tree: ProgressionTreeKind.Culture, exclusiveGroupId: "g1"),
                MakeNode("c3", tree: ProgressionTreeKind.Culture, excludes: ["c1"]),
            ]));

            // Cycles in RequiresNodeIds (2-node and 3-node)
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("a", requires: ["b"]),
                MakeNode("b", requires: ["a"]),
            ]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("a", requires: ["b"]),
                MakeNode("b", requires: ["c"]),
                MakeNode("c", requires: ["a"]),
            ]));

            // Contradictory prerequisites (direct, exclusive peer, and cross-tree diamond)
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("c1", tree: ProgressionTreeKind.Culture, exclusiveGroupId: "g"),
                MakeNode("c2", tree: ProgressionTreeKind.Culture, exclusiveGroupId: "g"),
                MakeNode("c3", tree: ProgressionTreeKind.Culture, requires: ["c1", "c2"]),
            ]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("c1", tree: ProgressionTreeKind.Culture),
                MakeNode("t1", tree: ProgressionTreeKind.Technology, requires: ["c1"], forbiddenBy: ["c1"]),
            ]));
            Assert.Throws<ArgumentException>(() => new ProgressionGraph([
                MakeNode("c1", tree: ProgressionTreeKind.Culture),
                MakeNode("t1", tree: ProgressionTreeKind.Technology, forbiddenBy: ["c1"]),
                MakeNode("t2", tree: ProgressionTreeKind.Technology, requires: ["t1", "c1"]),
            ]));
        }
    }

    [Test]
    public void ProgressionGraphQueriesReturnDeterministicResultsAndValidateArguments()
    {
        var emptyGraph = new ProgressionGraph([]);
        Assert.That(emptyGraph.Nodes, Is.Empty);
        Assert.That(emptyGraph.Contains("anything"), Is.False);
        Assert.That(emptyGraph.TryGetNode(" ", out _), Is.False);

        ProgressionNode techRoot = MakeNode("t_root", ProgressionTreeKind.Technology, ProgressionEra.Ancient);
        ProgressionNode techSpace = MakeNode("t_space", ProgressionTreeKind.Technology, ProgressionEra.Space, requires: ["t_root"], forbiddenBy: ["c_b"]);
        ProgressionNode cultureA = MakeNode("c_a", ProgressionTreeKind.Culture, ProgressionEra.Ancient, exclusiveGroupId: "c_fork");
        ProgressionNode cultureB = MakeNode("c_b", ProgressionTreeKind.Culture, ProgressionEra.Ancient, exclusiveGroupId: "c_fork");
        ProgressionNode lawA = MakeNode("l_a", ProgressionTreeKind.Laws, ProgressionEra.Space, excludes: ["l_b"]);
        ProgressionNode lawB = MakeNode("l_b", ProgressionTreeKind.Laws, ProgressionEra.Space, excludes: ["l_a"]);

        var graph = new ProgressionGraph([techRoot, techSpace, cultureA, cultureB, lawA, lawB]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(graph.Nodes, Has.Count.EqualTo(6));
            Assert.That(graph.Contains("t_root"), Is.True);
            Assert.That(graph.Contains(" "), Is.False);
            Assert.That(graph.Contains("unknown"), Is.False);

            Assert.That(graph.TryGetNode("t_space", out ProgressionNode? found), Is.True);
            Assert.That(found, Is.SameAs(techSpace));
            Assert.That(graph.TryGetNode("missing", out ProgressionNode? missing), Is.False);
            Assert.That(missing, Is.Null);

            Assert.That(graph.GetNode("c_a"), Is.SameAs(cultureA));
            Assert.Throws<ArgumentNullException>(() => graph.GetNode(null!));
            Assert.Throws<ArgumentException>(() => graph.GetNode(" "));
            Assert.Throws<KeyNotFoundException>(() => graph.GetNode("missing"));

            Assert.That(graph.GetNodesInTree(ProgressionTreeKind.Technology), Is.EqualTo(new[] { techRoot, techSpace }));
            Assert.That(graph.GetNodesInTree(ProgressionTreeKind.Technology, ProgressionEra.Ancient), Is.EqualTo(new[] { techRoot }));
            Assert.That(graph.GetNodesInTree(ProgressionTreeKind.Technology, ProgressionEra.Space), Is.EqualTo(new[] { techSpace }));
            Assert.That(graph.GetNodesInTree(ProgressionTreeKind.Culture), Is.EqualTo(new[] { cultureA, cultureB }));
            Assert.That(graph.GetNodesInTree(ProgressionTreeKind.Laws, ProgressionEra.Ancient), Is.Empty);

            Assert.Throws<ArgumentOutOfRangeException>(() => graph.GetNodesInTree((ProgressionTreeKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => graph.GetNodesInTree(ProgressionTreeKind.Technology, (ProgressionEra)99));

            Assert.That(graph.GetExclusivePeers("c_a"), Is.EqualTo(new[] { cultureB }));
            Assert.That(graph.GetExclusivePeers("l_b"), Is.EqualTo(new[] { lawA }));
            Assert.That(graph.GetExclusivePeers("t_root"), Is.Empty);

            Assert.That(graph.GetDependentNodes("t_root"), Is.EqualTo(new[] { techSpace }));
            Assert.That(graph.GetDependentNodes("t_space"), Is.Empty);

            Assert.That(graph.GetDirectlyForbiddenNodes("c_b"), Is.EqualTo(new[] { techSpace }));
            Assert.That(graph.GetDirectlyForbiddenNodes("c_a"), Is.Empty);
        }
    }
}
