namespace Civitas.Core.Events;

/// <summary>
/// Immutable, replay-safe snapshot of a <see cref="DomainEventCollector"/> capturing its monotonic
/// sequence cursor and buffered events.
/// </summary>
public sealed class DomainEventCollectorSnapshot
{
    internal DomainEventCollectorSnapshot(long nextSequenceNumber, IReadOnlyList<IDomainEvent> events)
    {
        NextSequenceNumber = nextSequenceNumber;
        Events = events;
    }

    /// <summary>Gets the next sequence number to be assigned upon restoration.</summary>
    public long NextSequenceNumber { get; }

    /// <summary>Gets the immutable ordered event list captured in this snapshot.</summary>
    public IReadOnlyList<IDomainEvent> Events { get; }
}

/// <summary>
/// Deterministic, non-static, per-instance domain event collector assigning strictly monotonic
/// 1-based <see cref="IDomainEvent.SequenceNumber"/> values and providing bounded, replay-safe snapshots.
/// </summary>
public sealed class DomainEventCollector
{
    /// <summary>Default maximum number of buffered events retained before oldest pending entries are evicted.</summary>
    public const int DefaultMaxRetainedEvents = 512;

    private readonly List<IDomainEvent> _events = [];
    private long _nextSequenceNumber = 1L;
    private bool _isEvaluatingFactory;

    /// <summary>
    /// Initializes a new <see cref="DomainEventCollector"/> with bounded capacity <paramref name="maxRetainedEvents"/>.
    /// </summary>
    public DomainEventCollector(int maxRetainedEvents = DefaultMaxRetainedEvents)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxRetainedEvents, 1);
        MaxRetainedEvents = maxRetainedEvents;
    }

    /// <summary>Gets the maximum number of buffered events retained in memory.</summary>
    public int MaxRetainedEvents { get; }

    /// <summary>Gets the number of pending events currently buffered.</summary>
    public int Count => _events.Count;

    /// <summary>Gets the next monotonic sequence number that will be assigned to the next recorded event.</summary>
    public long NextSequenceNumber => _nextSequenceNumber;

    /// <summary>Gets the most recently assigned sequence number, or <c>0</c> if no events have been recorded yet.</summary>
    public long LastAssignedSequenceNumber => _nextSequenceNumber - 1L;

    /// <summary>
    /// Records an immutable <see cref="DomainEventBase"/> instance, returning a copy stamped with the
    /// next strictly monotonic <see cref="IDomainEvent.SequenceNumber"/>.
    /// </summary>
    public TEvent Record<TEvent>(TEvent domainEvent) where TEvent : DomainEventBase
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        if (_isEvaluatingFactory)
        {
            throw new InvalidOperationException("Cannot record events reentrantly while evaluating an event factory.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(domainEvent.TurnNumber, 1);

        long assignedSequence = _nextSequenceNumber;
        TEvent sequenced = (TEvent)(domainEvent with { SequenceNumber = assignedSequence });
        _nextSequenceNumber = checked(assignedSequence + 1L);
        AppendBounded(sequenced);
        return sequenced;
    }

    /// <summary>
    /// Invokes <paramref name="eventFactory"/> with the next monotonic sequence number, validates the
    /// resulting <see cref="IDomainEvent"/>, buffers it, and advances the sequence counter.
    /// </summary>
    public TEvent Record<TEvent>(Func<long, TEvent> eventFactory) where TEvent : class, IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(eventFactory);
        if (_isEvaluatingFactory)
        {
            throw new InvalidOperationException("Reentrant Record(Func<long, TEvent>) invocations are not supported.");
        }

        long expectedSequence = _nextSequenceNumber;
        TEvent created;
        _isEvaluatingFactory = true;
        try
        {
            created = eventFactory(expectedSequence)
                ?? throw new ArgumentException("Event factory returned null.", nameof(eventFactory));
        }
        finally
        {
            _isEvaluatingFactory = false;
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(created.TurnNumber, 1);
        if (_nextSequenceNumber != expectedSequence || created.SequenceNumber != expectedSequence)
        {
            throw new ArgumentException(
                $"Event factory must assign sequence number {expectedSequence}, got {created.SequenceNumber}.",
                nameof(eventFactory));
        }

        _nextSequenceNumber = checked(expectedSequence + 1L);
        AppendBounded(created);
        return created;
    }

    /// <summary>
    /// Records an <see cref="IDomainEvent"/>, automatically assigning the next monotonic sequence number
    /// for <see cref="DomainEventBase"/> instances or verifying sequence continuity for custom implementations.
    /// </summary>
    public IDomainEvent Record(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        if (domainEvent is DomainEventBase baseEvent)
        {
            return Record(baseEvent);
        }

        if (_isEvaluatingFactory)
        {
            throw new InvalidOperationException("Cannot record events reentrantly while evaluating an event factory.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(domainEvent.TurnNumber, 1);
        long expectedSequence = _nextSequenceNumber;
        if (domainEvent.SequenceNumber != expectedSequence)
        {
            throw new ArgumentException(
                $"Custom IDomainEvent must carry sequence number {expectedSequence} (or inherit DomainEventBase).",
                nameof(domainEvent));
        }

        _nextSequenceNumber = checked(expectedSequence + 1L);
        AppendBounded(domainEvent);
        return domainEvent;
    }

    /// <summary>
    /// Returns an immutable snapshot of all currently buffered events in ascending sequence order without removing them.
    /// </summary>
    public IReadOnlyList<IDomainEvent> PeekAll() =>
        _events.Count == 0
            ? Array.AsReadOnly(Array.Empty<IDomainEvent>())
            : Array.AsReadOnly(_events.ToArray());

    /// <summary>
    /// Returns all currently buffered events in ascending sequence order and empties the pending buffer
    /// while preserving the monotonic sequence counter.
    /// </summary>
    public IReadOnlyList<IDomainEvent> Drain()
    {
        if (_events.Count == 0)
        {
            return Array.AsReadOnly(Array.Empty<IDomainEvent>());
        }

        IDomainEvent[] drained = _events.ToArray();
        _events.Clear();
        return Array.AsReadOnly(drained);
    }

    /// <summary>
    /// Empties all currently buffered pending events while preserving the monotonic sequence counter.
    /// </summary>
    public void Clear() => _events.Clear();

    internal void RemovePendingAfterSequence(long maxKeptSequenceNumber)
    {
        for (int i = _events.Count - 1; i >= 0; i--)
        {
            if (_events[i].SequenceNumber > maxKeptSequenceNumber)
            {
                _events.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Captures an immutable, replay-safe snapshot of the collector's sequence cursor and pending buffer.
    /// </summary>
    public DomainEventCollectorSnapshot CaptureSnapshot() =>
        new(_nextSequenceNumber, PeekAll());

    /// <summary>
    /// Restores the collector's sequence cursor and pending buffer from <paramref name="snapshot"/>.
    /// </summary>
    public void RestoreSnapshot(DomainEventCollectorSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentOutOfRangeException.ThrowIfLessThan(snapshot.NextSequenceNumber, 1L);
        if (snapshot.Events.Count > MaxRetainedEvents)
        {
            throw new ArgumentException(
                $"Snapshot contains {snapshot.Events.Count} events, exceeding collector capacity {MaxRetainedEvents}.",
                nameof(snapshot));
        }

        long previousSeq = 0L;
        foreach (IDomainEvent item in snapshot.Events)
        {
            ArgumentNullException.ThrowIfNull(item, nameof(snapshot));
            if (item.SequenceNumber <= previousSeq || item.SequenceNumber >= snapshot.NextSequenceNumber)
            {
                throw new ArgumentException(
                    "Snapshot events must have strictly increasing SequenceNumber values below NextSequenceNumber.",
                    nameof(snapshot));
            }

            previousSeq = item.SequenceNumber;
        }

        _events.Clear();
        _events.AddRange(snapshot.Events);
        _nextSequenceNumber = snapshot.NextSequenceNumber;
    }

    private void AppendBounded(IDomainEvent domainEvent)
    {
        while (_events.Count >= MaxRetainedEvents)
        {
            _events.RemoveAt(0);
        }

        _events.Add(domainEvent);
    }
}
