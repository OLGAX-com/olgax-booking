using Microsoft.Extensions.Options;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.Integrations.Reminders;

namespace OlgaxBook.API.Services;

/// <summary>
/// In-monolith ASP.NET Core <see cref="BackgroundService"/> polling and dispatching due
/// scheduled appointment reminders (<c>M4-F02</c> / <c>T-M4F02-1</c>).
/// </summary>
public sealed class ReminderBackgroundService : BackgroundService
{
    private const double MinPollIntervalSeconds = 0.02;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ReminderSettings _settings;
    private readonly ILogger<ReminderBackgroundService> _logger;

    public ReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOptions<ReminderSettings> options,
        ILogger<ReminderBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _settings = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Executes a single scoped due-reminder dispatch sweep.
    /// </summary>
    public async Task<ReminderDispatchSummary> RunSweepOnceAsync(
        CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var reminderService = scope.ServiceProvider.GetRequiredService<IReminderService>();

        return await reminderService.DispatchDueRemindersAsync(
            batchSize: _settings.BatchSize,
            cancellationToken: cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Enabled)
        {
            _logger.LogInformation(
                "{WorkerName} is disabled via configuration.",
                nameof(ReminderBackgroundService));
            return;
        }

        if (_settings.InitialDelaySeconds > 0)
        {
            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(_settings.InitialDelaySeconds),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }

        await ExecuteSafeSweepAsync(stoppingToken);

        var interval = TimeSpan.FromSeconds(
            Math.Max(MinPollIntervalSeconds, _settings.PollIntervalSeconds));

        using var timer = new PeriodicTimer(interval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await ExecuteSafeSweepAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful host shutdown.
        }
    }

    private async Task ExecuteSafeSweepAsync(CancellationToken stoppingToken)
    {
        try
        {
            var summary = await RunSweepOnceAsync(stoppingToken);

            if (summary.CandidatesFound > 0)
            {
                _logger.LogInformation(
                    "Reminder sweep processed {CandidatesFound} due candidates (Sent: {SentCount}, Cancelled: {CancelledCount}, Failed: {FailedCount}, SkippedClaim: {SkippedClaimCount}).",
                    summary.CandidatesFound,
                    summary.SentCount,
                    summary.CancelledCount,
                    summary.FailedCount,
                    summary.SkippedClaimCount);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Unexpected error during {WorkerName} polling sweep.",
                nameof(ReminderBackgroundService));
        }
    }
}
