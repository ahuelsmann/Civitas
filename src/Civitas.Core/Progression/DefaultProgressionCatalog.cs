namespace Civitas.Core.Progression;

/// <summary>
/// Curated Ancient and Space Age progression catalog demonstrating an open Technology tree,
/// mutually exclusive forks in Culture and Laws, and cross-tree constraints across all three trees.
/// </summary>
public static class DefaultProgressionCatalog
{
    /// <summary>Exclusive branch group ID for the Ancient Era Culture ethos fork.</summary>
    public const string AncientCultureForkGroupId = "culture_ancient_ethos";

    /// <summary>Exclusive branch group ID for the Space Era Culture doctrine fork.</summary>
    public const string SpaceCultureForkGroupId = "culture_space_doctrine";

    /// <summary>Exclusive branch group ID for the Ancient Era Laws trade fork.</summary>
    public const string AncientLawsForkGroupId = "laws_ancient_trade";

    /// <summary>Exclusive branch group ID for the Space Era Laws governance fork.</summary>
    public const string SpaceLawsForkGroupId = "laws_space_governance";

    public const string FireNodeId = "tech_fire";
    public const string AgricultureNodeId = "tech_agriculture";
    public const string CartographyNodeId = "tech_cartography";
    public const string WritingNodeId = "tech_writing";
    public const string BronzeWorkingNodeId = "tech_bronze_working";
    public const string AstronomyNodeId = "tech_astronomy";

    public const string OrbitalMechanicsNodeId = "tech_orbital_mechanics";
    public const string SpaceportEngineeringNodeId = "tech_spaceport_engineering";
    public const string FusionPropulsionNodeId = "tech_fusion_propulsion";
    public const string DecentralizedMeshNetworksNodeId = "tech_decentralized_mesh_networks";
    public const string AutomatedSurveillanceGridNodeId = "tech_automated_surveillance_grid";
    public const string OrbitalTradeNetworkNodeId = "tech_orbital_trade_network";
    public const string ColonyShipsNodeId = "tech_colony_ships";
    public const string JumpGatePhysicsNodeId = "tech_jump_gate_physics";

    public const string CivicOpennessNodeId = "culture_civic_openness";
    public const string AuthoritarianOrderNodeId = "culture_authoritarian_order";
    public const string CosmopolitanFederationNodeId = "culture_cosmopolitan_federation";
    public const string TerranSupremacyNodeId = "culture_terran_supremacy";

    public const string FreeTradeCharterNodeId = "law_free_trade_charter";
    public const string StateCustomsMonopolyNodeId = "law_state_customs_monopoly";
    public const string AutonomousColoniesNodeId = "law_autonomous_colonies";
    public const string ImperialCentralizationNodeId = "law_imperial_centralization";

    /// <summary>
    /// Creates and validates the default Ancient + Space Age <see cref="ProgressionGraph"/>.
    /// </summary>
    public static ProgressionGraph CreateGraph()
    {
        ProgressionNode[] nodes =
        [
            // Technology — Ancient Era (Open tree)
            new(
                id: FireNodeId,
                name: "Fire",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Ancient,
                creditCost: 5,
                summary: "Advantage: Light — ignites campfires in early settlements and equips Settler-Families with burning torches (5 turns after founding your first settlement).",
                researchTurns: 5),
            new(
                id: AgricultureNodeId,
                name: "Agriculture",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Ancient,
                creditCost: 8,
                summary: "Irrigated fields and granary planning supporting Pioneer Camps and early growth.",
                requiresNodeIds: [FireNodeId]),
            new(
                id: CartographyNodeId,
                name: "Cartography & Scouting",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Ancient,
                creditCost: 10,
                summary: "Surveyed hex bearings, frontier reconnaissance, and coastal navigation.",
                requiresNodeIds: [FireNodeId]),
            new(
                id: WritingNodeId,
                name: "Writing & Archives",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Ancient,
                creditCost: 12,
                summary: "Codified civic charters and customs ledgers. Required for Ancient Laws.",
                requiresNodeIds: [AgricultureNodeId]),
            new(
                id: BronzeWorkingNodeId,
                name: "Bronze Working",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Ancient,
                creditCost: 14,
                summary: "Metallurgy for tools, fortified border lines, and early planetary infrastructure.",
                requiresNodeIds: [AgricultureNodeId]),
            new(
                id: AstronomyNodeId,
                name: "Celestial Astronomy",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Ancient,
                creditCost: 18,
                summary: "Star charts and orbital geometry bridging Ancient navigation to Spaceflight.",
                requiresNodeIds: [WritingNodeId, CartographyNodeId]),

            // Technology — Space Era (Open tree + Cross-Tree constraints with Culture & Laws)
            new(
                id: OrbitalMechanicsNodeId,
                name: "Orbital Mechanics",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Space,
                creditCost: 26,
                summary: "Launch trajectories, orbital probes, and initial Solar System fog reconnaissance.",
                requiresNodeIds: [AstronomyNodeId]),
            new(
                id: SpaceportEngineeringNodeId,
                name: "Spaceport Engineering",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Space,
                creditCost: 34,
                summary: "Planetary launch complexes unlocking Space Metals, Fusion Fuel, and Exotics logistics.",
                requiresNodeIds: [OrbitalMechanicsNodeId, BronzeWorkingNodeId]),
            new(
                id: FusionPropulsionNodeId,
                name: "Fusion Propulsion",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Space,
                creditCost: 42,
                summary: "Helium-3 plasma drives powering interplanetary freighters and deep-space ships.",
                requiresNodeIds: [SpaceportEngineeringNodeId]),
            new(
                id: DecentralizedMeshNetworksNodeId,
                name: "Decentralized Mesh Networks",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Space,
                creditCost: 36,
                summary: "Citizen-operated orbital telemetry relays requiring open civic governance.",
                requiresNodeIds: [OrbitalMechanicsNodeId],
                forbiddenByNodeIds: [AuthoritarianOrderNodeId]),
            new(
                id: AutomatedSurveillanceGridNodeId,
                name: "Automated Surveillance Grid",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Space,
                creditCost: 36,
                summary: "Centralized orbital inspection relays aligned with state customs enforcement.",
                requiresNodeIds: [OrbitalMechanicsNodeId, StateCustomsMonopolyNodeId],
                forbiddenByNodeIds: [CivicOpennessNodeId]),
            new(
                id: OrbitalTradeNetworkNodeId,
                name: "Orbital Trade Network",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Space,
                creditCost: 40,
                summary: "Automated commercial freighter corridors across Sol enabled by free-trade charters.",
                requiresNodeIds: [SpaceportEngineeringNodeId, FreeTradeCharterNodeId]),
            new(
                id: ColonyShipsNodeId,
                name: "Colony Ships",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Space,
                creditCost: 52,
                summary: "Long-range settler vessels capable of founding colonies on outer worlds.",
                requiresNodeIds: [FusionPropulsionNodeId]),
            new(
                id: JumpGatePhysicsNodeId,
                name: "Jump Gate Physics",
                tree: ProgressionTreeKind.Technology,
                era: ProgressionEra.Space,
                creditCost: 70,
                summary: "Exotic-matter transit apertures connecting distant star systems across the Galaxy map.",
                requiresNodeIds: [ColonyShipsNodeId]),

            // Culture — Ancient Era Fork
            new(
                id: CivicOpennessNodeId,
                name: "Civic Openness",
                tree: ProgressionTreeKind.Culture,
                era: ProgressionEra.Ancient,
                creditCost: 10,
                summary: "Pluralistic assemblies and open frontier discourse rejecting authoritarian surveillance.",
                exclusiveBranchGroupId: AncientCultureForkGroupId,
                excludesNodeIds: [AuthoritarianOrderNodeId]),
            new(
                id: AuthoritarianOrderNodeId,
                name: "Authoritarian Order",
                tree: ProgressionTreeKind.Culture,
                era: ProgressionEra.Ancient,
                creditCost: 10,
                summary: "Centralized command ethos and strict frontier security incompatible with open mesh networks.",
                exclusiveBranchGroupId: AncientCultureForkGroupId,
                excludesNodeIds: [CivicOpennessNodeId]),

            // Culture — Space Era Fork
            new(
                id: CosmopolitanFederationNodeId,
                name: "Cosmopolitan Federation",
                tree: ProgressionTreeKind.Culture,
                era: ProgressionEra.Space,
                creditCost: 38,
                summary: "Voluntary interplanetary commonwealth championing regional colonial governance.",
                exclusiveBranchGroupId: SpaceCultureForkGroupId,
                requiresNodeIds: [OrbitalMechanicsNodeId],
                excludesNodeIds: [TerranSupremacyNodeId]),
            new(
                id: TerranSupremacyNodeId,
                name: "Terran Supremacy",
                tree: ProgressionTreeKind.Culture,
                era: ProgressionEra.Space,
                creditCost: 38,
                summary: "Earth-first strategic hegemony opposing autonomous colonial charters.",
                exclusiveBranchGroupId: SpaceCultureForkGroupId,
                requiresNodeIds: [OrbitalMechanicsNodeId],
                excludesNodeIds: [CosmopolitanFederationNodeId]),

            // Laws — Ancient Era Fork
            new(
                id: FreeTradeCharterNodeId,
                name: "Free Trade Charter",
                tree: ProgressionTreeKind.Laws,
                era: ProgressionEra.Ancient,
                creditCost: 12,
                summary: "Open merchant charters at border crossings favoring commercial space lanes.",
                exclusiveBranchGroupId: AncientLawsForkGroupId,
                requiresNodeIds: [WritingNodeId],
                excludesNodeIds: [StateCustomsMonopolyNodeId]),
            new(
                id: StateCustomsMonopolyNodeId,
                name: "State Customs Monopoly",
                tree: ProgressionTreeKind.Laws,
                era: ProgressionEra.Ancient,
                creditCost: 12,
                summary: "Sovereign tariff monopoly at checkpoints favoring state customs enforcement.",
                exclusiveBranchGroupId: AncientLawsForkGroupId,
                requiresNodeIds: [WritingNodeId],
                excludesNodeIds: [FreeTradeCharterNodeId]),

            // Laws — Space Era Fork
            new(
                id: AutonomousColoniesNodeId,
                name: "Autonomous Colonies Charter",
                tree: ProgressionTreeKind.Laws,
                era: ProgressionEra.Space,
                creditCost: 44,
                summary: "Self-governing colonial spaceports and logistics charters.",
                exclusiveBranchGroupId: SpaceLawsForkGroupId,
                requiresNodeIds: [ColonyShipsNodeId],
                excludesNodeIds: [ImperialCentralizationNodeId],
                forbiddenByNodeIds: [TerranSupremacyNodeId]),
            new(
                id: ImperialCentralizationNodeId,
                name: "Imperial Centralization Act",
                tree: ProgressionTreeKind.Laws,
                era: ProgressionEra.Space,
                creditCost: 44,
                summary: "Direct Earth-bound command over colonial freighters and governors.",
                exclusiveBranchGroupId: SpaceLawsForkGroupId,
                requiresNodeIds: [ColonyShipsNodeId],
                excludesNodeIds: [AutonomousColoniesNodeId],
                forbiddenByNodeIds: [CosmopolitanFederationNodeId]),
        ];

        return new ProgressionGraph(nodes);
    }
}
