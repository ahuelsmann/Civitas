using Civitas.Core.Events;

namespace Civitas.Application.Events;

/// <summary>
/// Synchronous, deterministic, type-safe publish/subscribe bus for <see cref="IDomainEvent"/> notifications
/// consumed by UI notifications, animation controllers, campaign chronicle, and audio cues.
/// </summary>
public interface IDomainEventBus
{
    /// <summary>
    /// Subscribes <paramref name="handler"/> to events assignable to <typeparamref name="TEvent"/>
    /// and returns an <see cref="IDisposable"/> token that unsubscribes idempotently when disposed.
    /// </summary>
    IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : IDomainEvent;

    /// <summary>
    /// Synchronously dispatches <paramref name="domainEvent"/> to all matching active subscribers
    /// in deterministic registration order.
    /// </summary>
    void Publish(IDomainEvent domainEvent);

    /// <summary>
    /// Synchronously dispatches every event in <paramref name="domainEvents"/> in enumeration order.
    /// </summary>
    void PublishRange(IEnumerable<IDomainEvent> domainEvents);
}
