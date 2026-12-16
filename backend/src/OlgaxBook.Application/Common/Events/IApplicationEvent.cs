namespace OlgaxBook.Application.Common.Events;

/// <summary>
/// Marker contract for strongly typed in-process domain/application events dispatched via
/// <see cref="IEventPublisher"/> (<c>SF-06</c>).
/// </summary>
public interface IApplicationEvent
{
    DateTimeOffset OccurredAtUtc { get; }
}
