using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using OlgaxBook.Application.Common.Events;
using OlgaxBook.Infrastructure.Events;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Common.Events;

[Collection(PostgresTestCollection.Name)]
public sealed class InProcessEventPublisherTests
{
    private readonly PostgresTestFixture _fixture;

    public InProcessEventPublisherTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task PublishAsync_WithZeroHandlers_CompletesCleanly()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();

        await publisher.PublishAsync(new AppointmentCreatedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task PublishAsync_WithMultipleHandlers_InvokesMatchingHandlersInOrderAndSkipsOthers()
    {
        var log = new List<string>();
        var services = new ServiceCollection();
        services.AddSingleton(log);
        services.AddLogging();
        services.AddScoped<IEventPublisher, InProcessEventPublisher>();
        services.AddScoped<IEventHandler<AppointmentCreatedEvent>, RecordingHandlerA>();
        services.AddScoped<IEventHandler<AppointmentCreatedEvent>, RecordingHandlerB>();
        services.AddScoped<IEventHandler<AppointmentCancelledEvent>, UnrelatedCancelledHandler>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();

        var expectedEvent = new AppointmentCreatedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);

        await publisher.PublishAsync(expectedEvent);

        Assert.Equal(
            [$"A:{expectedEvent.AppointmentId}", $"B:{expectedEvent.AppointmentId}"],
            log);
    }

    [Fact]
    public async Task PublishAsync_WhenFirstHandlerThrows_LogsErrorAndIsolatesRemainingHandlers()
    {
        var log = new List<string>();
        var logger = new CapturingLogger<InProcessEventPublisher>();

        var services = new ServiceCollection();
        services.AddSingleton(log);
        services.AddSingleton<ILogger<InProcessEventPublisher>>(logger);
        services.AddScoped<IEventPublisher, InProcessEventPublisher>();
        services.AddScoped<IEventHandler<AppointmentCreatedEvent>, ThrowingHandler>();
        services.AddScoped<IEventHandler<AppointmentCreatedEvent>, RecordingHandlerB>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();

        var @event = new AppointmentCreatedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);

        // Must NOT throw back to caller when a handler fails (e.g., SMTP outage).
        await publisher.PublishAsync(@event);

        // Second handler must still have executed.
        Assert.Equal([$"B:{@event.AppointmentId}"], log);
        Assert.Single(logger.Errors);
    }

    [Fact]
    public async Task PublishAsync_WhenCancellationRequested_PropagatesOperationCanceledException()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<IEventPublisher, InProcessEventPublisher>();
        services.AddScoped<IEventHandler<AppointmentCreatedEvent>, CancellationAwareHandler>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await publisher.PublishAsync(
                new AppointmentCreatedEvent(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow),
                cts.Token));
    }

    [Fact]
    public async Task PublishAsync_WithNullEvent_ThrowsArgumentNullException()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => publisher.PublishAsync<AppointmentCreatedEvent>(null!));
    }

    [Fact]
    public void ApplicationContainer_ResolvesScopedInProcessEventPublisher()
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var publisher = scope.ServiceProvider.GetService<IEventPublisher>();

        Assert.NotNull(publisher);
        Assert.IsType<InProcessEventPublisher>(publisher);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILogger<InProcessEventPublisher>>(NullLogger<InProcessEventPublisher>.Instance);
        services.AddScoped<IEventPublisher, InProcessEventPublisher>();
        return services.BuildServiceProvider();
    }

    private sealed class RecordingHandlerA(List<string> log) : IEventHandler<AppointmentCreatedEvent>
    {
        public Task HandleAsync(AppointmentCreatedEvent @event, CancellationToken cancellationToken = default)
        {
            log.Add($"A:{@event.AppointmentId}");
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingHandlerB(List<string> log) : IEventHandler<AppointmentCreatedEvent>
    {
        public Task HandleAsync(AppointmentCreatedEvent @event, CancellationToken cancellationToken = default)
        {
            log.Add($"B:{@event.AppointmentId}");
            return Task.CompletedTask;
        }
    }

    private sealed class UnrelatedCancelledHandler(List<string> log) : IEventHandler<AppointmentCancelledEvent>
    {
        public Task HandleAsync(AppointmentCancelledEvent @event, CancellationToken cancellationToken = default)
        {
            log.Add($"Cancelled:{@event.AppointmentId}");
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingHandler : IEventHandler<AppointmentCreatedEvent>
    {
        public Task HandleAsync(AppointmentCreatedEvent @event, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Simulated Mailpit SMTP failure.");
    }

    private sealed class CancellationAwareHandler : IEventHandler<AppointmentCreatedEvent>
    {
        public Task HandleAsync(AppointmentCreatedEvent @event, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Error)
            {
                Errors.Add(formatter(state, exception));
            }
        }
    }
}
