using Civitas.Core.Events;
using Civitas.Core.Simulation;
using Civitas.Core.Space;

namespace Civitas.Application.Events;

/// <summary>
/// Engine-free application service maintaining the bounded, localized Campaign Chronicle
/// and publishing domain events through <see cref="IDomainEventBus"/>.
/// </summary>
[CLSCompliant(false)]
public interface ICampaignEventLogService
{
    /// <summary>Gets the underlying domain event bus used to notify UI, animation, and audio subscribers.</summary>
    IDomainEventBus EventBus { get; }

    /// <summary>Gets the maximum number of chronicle entries retained before oldest entries are evicted.</summary>
    int MaxEntries { get; }

    /// <summary>Gets the current number of entries stored in the Campaign Chronicle.</summary>
    int Count { get; }

    /// <summary>Gets all retained chronicle entries ordered chronologically from oldest to newest.</summary>
    IReadOnlyList<CampaignEventLogEntry> Entries { get; }

    /// <summary>Raised whenever entries are appended, cleared, or re-localized.</summary>
    event EventHandler? ChronicleChanged;

    /// <summary>Returns retained chronicle entries ordered newest-first, optionally limited to <paramref name="maxCount"/>.</summary>
    IReadOnlyList<CampaignEventLogEntry> GetNewestFirst(int? maxCount = null);

    /// <summary>Returns retained chronicle entries for <paramref name="turnNumber"/>.</summary>
    IReadOnlyList<CampaignEventLogEntry> GetByTurn(int turnNumber, bool newestFirst = false);

    /// <summary>Formats <paramref name="domainEvent"/> using the active localization language.</summary>
    string FormatEvent(IDomainEvent domainEvent);

    /// <summary>Appends <paramref name="domainEvent"/> to the chronicle and publishes it on <see cref="EventBus"/>.</summary>
    CampaignEventLogEntry RecordAndPublish(IDomainEvent domainEvent);

    /// <summary>Drains all pending events from <paramref name="collector"/>, logs them, and publishes each in sequence order.</summary>
    IReadOnlyList<CampaignEventLogEntry> DrainAndPublish(DomainEventCollector collector);

    /// <summary>Drains all pending events from <paramref name="session"/>, logs them, and publishes each in sequence order.</summary>
    IReadOnlyList<CampaignEventLogEntry> DrainAndPublish(PlanetTurnSession session);

    /// <summary>Drains all pending events from <paramref name="campaign"/>, logs them, and publishes each in sequence order.</summary>
    [CLSCompliant(false)]
    IReadOnlyList<CampaignEventLogEntry> DrainAndPublish(MultiScaleCampaignSession campaign);

    /// <summary>Removes any retained chronicle entries whose <see cref="CampaignEventLogEntry.SequenceNumber"/> is in <paramref name="sequenceNumbers"/>.</summary>
    int RemoveEntriesBySequence(IEnumerable<long> sequenceNumbers);

    /// <summary>Clears all retained chronicle entries.</summary>
    void Clear();
}
