using HelpdeskSla.Api.BackgroundServices;
using HelpdeskSla.Application.Common.Options;
using HelpdeskSla.Application.Interfaces;
using HelpdeskSla.Application.Services;
using HelpdeskSla.Domain.Entities;
using HelpdeskSla.Domain.Enums;
using HelpdeskSla.Domain.Tests.ExceptionHandling;
using HelpdeskSla.Domain.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace HelpdeskSla.Domain.Tests.BackgroundServices;

public class SlaEscalationWorkerTests
{
    private static readonly DateTimeOffset StartTime = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static ServiceProvider BuildProvider(
        FakeTicketRepository tickets,
        FakeEscalationNotificationRepository notifications,
        FakeEscalationNotifier notifier,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        var services = new ServiceCollection();

        services.AddSingleton<ITicketRepository>(tickets);
        services.AddSingleton<IEscalationNotificationRepository>(notifications);
        services.AddSingleton<IEscalationNotifier>(notifier);
        services.AddSingleton(unitOfWork);
        services.AddSingleton(timeProvider);
        services.AddScoped<EscalationService>();
        services.AddScoped<EscalationNotificationDispatcher>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });
    }

    private static SlaEscalationWorker CreateWorker(ServiceProvider provider, TimeProvider timeProvider, ILogger<SlaEscalationWorker> logger, bool enabled = true)
    {
        return new SlaEscalationWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new EscalationOptions { Enabled = enabled }),
            timeProvider,
            logger);
    }

    [Fact]
    public async Task RunOnceAsync_OverdueTicket_EscalatesAndSendsNotificationInOneRun()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var tickets = new FakeTicketRepository();
        var notifications = new FakeEscalationNotificationRepository();
        var notifier = new FakeEscalationNotifier();
        var unitOfWork = new FakeUnitOfWork();

        var overdue = new Ticket("Overdue", "Açıklama", TicketPriority.High, fakeTime);
        tickets.Add(overdue);
        fakeTime.Advance(TimeSpan.FromHours(9));

        using var provider = BuildProvider(tickets, notifications, notifier, unitOfWork, fakeTime);
        var worker = CreateWorker(provider, fakeTime, new FakeLogger<SlaEscalationWorker>());

        // Act
        await worker.RunOnceAsync(CancellationToken.None);

        // Assert
        Assert.True(overdue.IsEscalated);
        Assert.Single(notifier.SentTickets);
        Assert.Same(overdue, notifier.SentTickets[0]);
        Assert.Equal(2, unitOfWork.SaveChangesCallCount);   
    }

    [Fact]
    public async Task RunOnceAsync_StepFails_LogsErrorAndDoesNotThrow()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var tickets = new FakeTicketRepository();
        tickets.Add(new Ticket("Overdue", "Açıklama", TicketPriority.High, fakeTime));
        fakeTime.Advance(TimeSpan.FromHours(9));

        var unitOfWork = new ThrowingUnitOfWork();
        var logger = new FakeLogger<SlaEscalationWorker>();

        using var provider = BuildProvider(tickets, new FakeEscalationNotificationRepository(), new FakeEscalationNotifier(), unitOfWork, fakeTime);
        var worker = CreateWorker(provider, fakeTime, logger);

        // Act
        var exception = await Record.ExceptionAsync(() => worker.RunOnceAsync(CancellationToken.None));

        // Assert
        Assert.Null(exception);
        Assert.Contains(LogLevel.Error, logger.LoggedLevels);
    }

    [Fact]
    public async Task ExecuteAsync_Disabled_StopsImmediatelyWithoutWork()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var tickets = new FakeTicketRepository();
        var overdue = new Ticket("Overdue", "Açıklama", TicketPriority.High, fakeTime);
        tickets.Add(overdue);
        fakeTime.Advance(TimeSpan.FromHours(9));

        using var provider = BuildProvider(tickets, new FakeEscalationNotificationRepository(), new FakeEscalationNotifier(), new FakeUnitOfWork(), fakeTime);
        var worker = CreateWorker(provider, fakeTime, new FakeLogger<SlaEscalationWorker>(), enabled: false);

        // Act
        await worker.StartAsync(CancellationToken.None);

        // Assert
        Assert.NotNull(worker.ExecuteTask);

        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(worker.ExecuteTask.IsCompleted);
        Assert.False(overdue.IsEscalated);

        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void HostedService_WithScopedDependencies_PassesScopeValidation()
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddOptions<EscalationOptions>();
        services.AddScoped<ITicketRepository, FakeTicketRepository>();
        services.AddScoped<IEscalationNotificationRepository, FakeEscalationNotificationRepository>();
        services.AddScoped<IEscalationNotifier, FakeEscalationNotifier>();
        services.AddScoped<IUnitOfWork, FakeUnitOfWork>();
        services.AddScoped<EscalationService>();
        services.AddScoped<EscalationNotificationDispatcher>();
        services.AddHostedService<SlaEscalationWorker>();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        var hostedServices = provider.GetServices<IHostedService>();

        Assert.Contains(hostedServices, service => service is SlaEscalationWorker);
    }
}