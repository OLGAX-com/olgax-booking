using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using OlgaxBook.Application.Common.Events;

namespace OlgaxBook.Infrastructure.Events;

/// <summary>
/// Scoped in-process <see cref="IEventPublisher"/> implementation (<c>SF-06</c> / Task 7).
/// Resolves all registered <see cref="IEventHandler{TEvent}"/> subscribers from the current
/// DI scope and isolates non-cancellation failures per handler so secondary side effects
/// (such as SMTP failures) never crash or roll back primary commands.
/// </summary>
public sealed class InProcessEventPublisher : IEventPublisher
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<InProcessEventPublisher> _logger;

    public InProcessEventPublisher(
        IServiceProvider serviceProvider,
        ILogger<InProcessEventPublisher> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task PublishAsync<TEvent>(
        TEvent @event,
        CancellationToken cancellationToken = default)
        where TEvent : IApplicationEvent
    {
        ArgumentNullException.ThrowIfNull(@event);

        var handlers = _serviceProvider.GetServices<IEventHandler<TEvent>>();

        foreach (var handler in handlers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await handler.HandleAsync(@event, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Event handler {HandlerType} failed while handling {EventType} occurred at {OccurredAtUtc}.",
                    handler.GetType().Name,
                    typeof(TEvent).Name,
                    @event.OccurredAtUtc);
            }
        }
    }
}
