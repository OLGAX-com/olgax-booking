namespace OlgaxBook.Application.Common.Events;

/// <summary>
/// Subscriber contract for handling an in-process <see cref="IApplicationEvent"/> (<c>SF-06</c>).
/// Handlers run inside the caller's DI scope so they can consume scoped services safely.
/// </summary>
public interface IEventHandler<in TEvent>
    where TEvent : IApplicationEvent
{
    Task HandleAsync(TEvent @event, CancellationToken cancellationToken = default);
}
