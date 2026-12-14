using Civitas.Core.Events;

namespace Civitas.Application.Events;

/// <summary>
/// Immutable, ordered Campaign Chronicle entry pairing a localized display message with its source <see cref="IDomainEvent"/>.
/// </summary>
public sealed record CampaignEventLogEntry(
    long SequenceNumber,
    int TurnNumber,
    string EventType,
    string LocalizationKey,
    string Message,
    IDomainEvent DomainEvent);
