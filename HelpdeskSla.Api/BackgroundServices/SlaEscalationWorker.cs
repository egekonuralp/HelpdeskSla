using HelpdeskSla.Application.Common.Options;
using HelpdeskSla.Application.Services;
using Microsoft.Extensions.Options;

namespace HelpdeskSla.Api.BackgroundServices;

public sealed class SlaEscalationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly EscalationOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SlaEscalationWorker> _logger;

    public SlaEscalationWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<EscalationOptions> options,
        TimeProvider timeProvider,
        ILogger<SlaEscalationWorker> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("SLA escalation worker is disabled.");
            return;
        }

        _logger.LogInformation(
            "SLA escalation worker started. Interval: {IntervalSeconds}s, batch size: {BatchSize}",
            _options.IntervalSeconds,
            _options.BatchSize);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.IntervalSeconds), _timeProvider);

        try
        {
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            
        }

        _logger.LogInformation("SLA escalation worker stopped.");
    }

    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await RunStepAsync("escalation", cancellationToken, async provider =>
        {
            var escalationService = provider.GetRequiredService<EscalationService>();

            var escalated = await escalationService.EscalateOverdueTicketsAsync(_options.BatchSize, cancellationToken);

            if (escalated > 0)
            {
                _logger.LogInformation("{Count} overdue ticket(s) escalated.", escalated);
            }
        });

        await RunStepAsync("notification dispatch", cancellationToken, async provider =>
        {
            var dispatcher = provider.GetRequiredService<EscalationNotificationDispatcher>();

            var sent = await dispatcher.DispatchPendingAsync(_options.MaxNotificationAttempts, _options.BatchSize, cancellationToken);

            if (sent > 0)
            {
                _logger.LogInformation("{Count} escalation notification(s) sent.", sent);
            }
        });
    }

    private async Task RunStepAsync(string stepName, CancellationToken cancellationToken, Func<IServiceProvider, Task> step)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();

            await step(scope.ServiceProvider);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SLA worker step '{Step}' failed. It will be retried on the next run.", stepName);
        }
    }
}