namespace Civitas.Core.Sites;

/// <summary>
/// Strategic classification for specialized planetary sites and multi-tier settlements.
/// </summary>
public enum SpecializedSiteKind
{
    /// <summary>Frontier outpost / pioneer base (Außenposten), upgradeable to <see cref="SmallCity"/>.</summary>
    Outpost = 0,

    /// <summary>Standard regional city (Kleine Stadt), upgradeable to <see cref="LargeCity"/>.</summary>
    SmallCity = 1,

    /// <summary>Upgraded metropolis (Große Stadt) with wider worked radius and higher yields.</summary>
    LargeCity = 2,

    /// <summary>Fortified border checkpoint/garrison enhancing border control and customs tariffs (Grenzposten).</summary>
    BorderPost = 3,

    /// <summary>Specialized high Materials and Energy production hub (Industriegebiet).</summary>
    IndustrialDistrict = 4,

    /// <summary>Concealed high-tech Area 51 research complex generating Energy, Credits, and Exotics (Geheime Versuchsanstalt).</summary>
    SecretResearchFacility = 5,

    /// <summary>Espionage and counter-intelligence command center extending sensor vision and site detection (Geheimdienst).</summary>
    IntelligenceHeadquarters = 6,

    /// <summary>Restricted fortified military bastion providing strong defense bonus with garrison upkeep (Militärgebiet).</summary>
    MilitaryZone = 7,
}

/// <summary>
/// Extension helpers for <see cref="SpecializedSiteKind"/>.
/// </summary>
public static class SpecializedSiteKindExtensions
{
    private static readonly IReadOnlyList<SpecializedSiteKind> AllKinds =
    [
        SpecializedSiteKind.Outpost,
        SpecializedSiteKind.SmallCity,
        SpecializedSiteKind.LargeCity,
        SpecializedSiteKind.BorderPost,
        SpecializedSiteKind.IndustrialDistrict,
        SpecializedSiteKind.SecretResearchFacility,
        SpecializedSiteKind.IntelligenceHeadquarters,
        SpecializedSiteKind.MilitaryZone,
    ];

    /// <summary>
    /// Gets all defined <see cref="SpecializedSiteKind"/> values in canonical order.
    /// </summary>
    public static IReadOnlyList<SpecializedSiteKind> All => AllKinds;

    /// <summary>
    /// Gets the canonical human-readable display name for <paramref name="kind"/>.
    /// </summary>
    public static string GetDisplayName(this SpecializedSiteKind kind) =>
        SpecializedSiteCatalog.GetSpec(kind).DisplayName;
}
