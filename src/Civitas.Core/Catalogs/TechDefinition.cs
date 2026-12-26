using Civitas.Core.Progression;

namespace Civitas.Core.Catalogs;

/// <summary>
/// Immutable data-driven definition for a technology progression node.
/// </summary>
public sealed record TechDefinition
{
    /// <summary>
    /// Initializes a new <see cref="TechDefinition"/>.
    /// </summary>
    public TechDefinition(
        string id,
        string displayNameKey,
        ProgressionEra era,
        int researchCost,
        IReadOnlyList<string>? prerequisiteTechIds = null,
        IReadOnlyList<string>? unlocksUnitIds = null,
        IReadOnlyList<string>? unlocksSiteIds = null,
        IReadOnlyList<string>? tags = null,
        bool? hasExplicitPrerequisiteTechIds = null,
        int researchTurns = 0)
    {
        Id = id;
        DisplayNameKey = displayNameKey;
        Era = era;
        ResearchCost = researchCost;
        ResearchTurns = researchTurns;
        PrerequisiteTechIds = CatalogCollectionHelper.CopyReadOnly(prerequisiteTechIds);
        UnlocksUnitIds = CatalogCollectionHelper.CopyReadOnly(unlocksUnitIds);
        UnlocksSiteIds = CatalogCollectionHelper.CopyReadOnly(unlocksSiteIds);
        Tags = CatalogCollectionHelper.CopyReadOnly(tags);
        HasExplicitPrerequisiteTechIds =
            (hasExplicitPrerequisiteTechIds ?? (prerequisiteTechIds is not null)) ||
            PrerequisiteTechIds.Count > 0;
    }

    /// <summary>Gets the stable unique technology identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the localization key for the technology display name.</summary>
    public string DisplayNameKey { get; }

    /// <summary>Gets the historical <see cref="ProgressionEra"/> of this technology.</summary>
    public ProgressionEra Era { get; }

    /// <summary>Gets the research/credit cost required to unlock this technology.</summary>
    public int ResearchCost { get; }

    /// <summary>Gets the optional turn-based research duration for this technology (0 if credit-only).</summary>
    public int ResearchTurns { get; }

    /// <summary>Gets the prerequisite technology IDs required prior to researching this technology.</summary>
    public IReadOnlyList<string> PrerequisiteTechIds { get; }

    /// <summary>Gets whether <see cref="PrerequisiteTechIds"/> was explicitly specified rather than omitted.</summary>
    public bool HasExplicitPrerequisiteTechIds { get; }

    /// <summary>Gets the unit definition IDs unlocked by this technology.</summary>
    public IReadOnlyList<string> UnlocksUnitIds { get; }

    /// <summary>Gets the site definition IDs unlocked by this technology.</summary>
    public IReadOnlyList<string> UnlocksSiteIds { get; }

    /// <summary>Gets descriptive classification tags for this technology.</summary>
    public IReadOnlyList<string> Tags { get; }
}
