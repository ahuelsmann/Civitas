using Civitas.Core.Events;

namespace Civitas.Application.Events;

/// <summary>
/// Thread-safe, synchronous, snapshot-safe <see cref="IDomainEventBus"/> implementation preserving
/// strict FIFO subscription and event delivery order while allowing safe subscribe, unsubscribe,
/// and re-entrant <see cref="Publish"/> calls during dispatch.
/// </summary>
public sealed class DomainEventBus : IDomainEventBus
{
    private readonly object _subscriptionLock = new();
    private readonly object _dispatchLock = new();
    private readonly List<SubscriptionEntry> _subscriptions = [];
    private readonly Queue<IDomainEvent> _pendingEvents = new();
    private int _dispatchThreadId = -1;

    /// <summary>Gets the total number of currently active subscriptions across all event types.</summary>
    public int SubscriberCount
    {
        get
        {
            lock (_subscriptionLock)
            {
                return _subscriptions.Count;
            }
        }
    }

    /// <summary>
    /// Counts active subscriptions matching exact event type <typeparamref name="TEvent"/>.
    /// </summary>
    public int CountSubscribers<TEvent>() where TEvent : IDomainEvent
    {
        Type targetType = typeof(TEvent);
        lock (_subscriptionLock)
        {
            int count = 0;
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                if (_subscriptions[i].EventType == targetType)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <inheritdoc />
    public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(handler);

        var entry = new SubscriptionEntry(
            typeof(TEvent),
            evt => handler((TEvent)evt));

        lock (_subscriptionLock)
        {
            _subscriptions.Add(entry);
        }

        return new SubscriptionToken(this, entry);
    }

    /// <inheritdoc />
    public void Publish(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        int currentThreadId = Environment.CurrentManagedThreadId;
        if (Volatile.Read(ref _dispatchThreadId) == currentThreadId)
        {
            _pendingEvents.Enqueue(domainEvent);
            return;
        }

        lock (_dispatchLock)
        {
            Volatile.Write(ref _dispatchThreadId, currentThreadId);
            try
            {
                DispatchSingle(domainEvent);
                while (_pendingEvents.Count > 0)
                {
                    DispatchSingle(_pendingEvents.Dequeue());
                }
            }
            finally
            {
                _pendingEvents.Clear();
                Volatile.Write(ref _dispatchThreadId, -1);
            }
        }
    }

    /// <inheritdoc />
    public void PublishRange(IEnumerable<IDomainEvent> domainEvents)
    {
        ArgumentNullException.ThrowIfNull(domainEvents);

        var batch = new List<IDomainEvent>();
        foreach (IDomainEvent domainEvent in domainEvents)
        {
            ArgumentNullException.ThrowIfNull(domainEvent, nameof(domainEvents));
            batch.Add(domainEvent);
        }

        if (batch.Count == 0)
        {
            return;
        }

        int currentThreadId = Environment.CurrentManagedThreadId;
        if (Volatile.Read(ref _dispatchThreadId) == currentThreadId)
        {
            for (int i = 0; i < batch.Count; i++)
            {
                _pendingEvents.Enqueue(batch[i]);
            }

            return;
        }

        lock (_dispatchLock)
        {
            Volatile.Write(ref _dispatchThreadId, currentThreadId);
            try
            {
                for (int i = 1; i < batch.Count; i++)
                {
                    _pendingEvents.Enqueue(batch[i]);
                }

                DispatchSingle(batch[0]);
                while (_pendingEvents.Count > 0)
                {
                    DispatchSingle(_pendingEvents.Dequeue());
                }
            }
            finally
            {
                _pendingEvents.Clear();
                Volatile.Write(ref _dispatchThreadId, -1);
            }
        }
    }

    private void DispatchSingle(IDomainEvent domainEvent)
    {
        SubscriptionEntry[] snapshot;
        lock (_subscriptionLock)
        {
            if (_subscriptions.Count == 0)
            {
                return;
            }

            var matched = new List<SubscriptionEntry>(_subscriptions.Count);
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                SubscriptionEntry entry = _subscriptions[i];
                if (!Volatile.Read(ref entry.IsDisposed) && entry.EventType.IsInstanceOfType(domainEvent))
                {
                    matched.Add(entry);
                }
            }

            if (matched.Count == 0)
            {
                return;
            }

            snapshot = matched.ToArray();
        }

        for (int i = 0; i < snapshot.Length; i++)
        {
            SubscriptionEntry entry = snapshot[i];
            if (Volatile.Read(ref entry.IsDisposed))
            {
                continue;
            }

            entry.Invoker(domainEvent);
        }
    }

    private void Unsubscribe(SubscriptionEntry entry)
    {
        if (Interlocked.Exchange(ref entry.IsDisposedFlag, 1) != 0)
        {
            return;
        }

        Volatile.Write(ref entry.IsDisposed, true);
        lock (_subscriptionLock)
        {
            _ = _subscriptions.Remove(entry);
        }
    }

    private sealed class SubscriptionEntry(Type eventType, Action<IDomainEvent> invoker)
    {
        public Type EventType { get; } = eventType;

        public Action<IDomainEvent> Invoker { get; } = invoker;

        public bool IsDisposed;

        public int IsDisposedFlag;
    }

    private sealed class SubscriptionToken(DomainEventBus owner, SubscriptionEntry entry) : IDisposable
    {
        public void Dispose() => owner.Unsubscribe(entry);
    }
}
