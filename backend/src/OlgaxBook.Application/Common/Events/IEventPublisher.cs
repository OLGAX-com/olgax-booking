namespace OlgaxBook.Application.Common.Events;

/// <summary>
/// Publishes strongly typed in-process events to all registered <see cref="IEventHandler{TEvent}"/>
/// subscribers without external brokers or tight module coupling (<c>SF-06</c>).
/// </summary>
public interface IEventPublisher
{
    Task PublishAsync<TEvent>(
        TEvent @event,
        CancellationToken cancellationToken = default)
        where TEvent : IApplicationEvent;
}
