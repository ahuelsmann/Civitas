namespace Civitas.Core.Events;

/// <summary>
/// Engine-free, deterministic, immutable domain event contract emitted by simulation actions and turn progression.
/// </summary>
public interface IDomainEvent
{
    /// <summary>
    /// Gets the strictly monotonic, per-collector 1-based sequence number assigned when recorded.
    /// </summary>
    long SequenceNumber { get; }

    /// <summary>
    /// Gets the 1-based campaign or planetary turn number in which the event occurred.
    /// </summary>
    int TurnNumber { get; }

    /// <summary>
    /// Gets the stable, machine-readable event type identifier (for example <c>"unit.moved"</c>).
    /// </summary>
    string EventType { get; }

    /// <summary>
    /// Gets the localization template key used to format this event in the Campaign Chronicle.
    /// </summary>
    string LocalizationKey { get; }
}

/// <summary>
/// Shared immutable record base implementing <see cref="IDomainEvent"/> so <see cref="DomainEventCollector"/>
/// can assign monotonic sequence numbers via non-destructive <see langword="with"/> expressions.
/// </summary>
public abstract record DomainEventBase(long SequenceNumber, int TurnNumber) : IDomainEvent
{
    /// <inheritdoc />
    public abstract string EventType { get; }

    /// <inheritdoc />
    public abstract string LocalizationKey { get; }
}
