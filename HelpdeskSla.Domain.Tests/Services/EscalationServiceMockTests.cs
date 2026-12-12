using HelpdeskSla.Application.Interfaces;
using HelpdeskSla.Application.Services;
using HelpdeskSla.Domain.Entities;
using HelpdeskSla.Domain.Enums;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace HelpdeskSla.Domain.Tests.Services;

public class EscalationServiceMockTests
{
    private static readonly DateTimeOffset StartTime = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task EscalateOverdueTicketsAsync_AsksRepositoryWithCurrentTimeAndSavesOnce()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = Substitute.For<ITicketRepository>();
        var notifications = Substitute.For<IEscalationNotificationRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();

        var overdue = new Ticket("Overdue", "Açıklama", TicketPriority.High, fakeTime);
        fakeTime.Advance(TimeSpan.FromHours(9));
        var now = StartTime.AddHours(9);

        repository
            .GetOverdueUnescalatedAsync(now, 50, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Ticket>>(new List<Ticket> { overdue }));

        var service = new EscalationService(repository, notifications, unitOfWork, fakeTime);

        // Act
        var count = await service.EscalateOverdueTicketsAsync(batchSize: 50);

        // Assert
        Assert.Equal(1, count);

        // Assert
        await repository.Received(1).GetOverdueUnescalatedAsync(now, 50, Arg.Any<CancellationToken>());
        await notifications.Received(1).AddAsync(Arg.Is<EscalationNotification>(n => n.Ticket == overdue), Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EscalateOverdueTicketsAsync_NothingOverdue_NeverSavesOrNotifies()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = Substitute.For<ITicketRepository>();
        var notifications = Substitute.For<IEscalationNotificationRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();

        repository
            .GetOverdueUnescalatedAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Ticket>>(new List<Ticket>()));

        var service = new EscalationService(repository, notifications, unitOfWork, fakeTime);

        // Act
        await service.EscalateOverdueTicketsAsync(batchSize: 100);

        // Assert
        await notifications.DidNotReceive().AddAsync(Arg.Any<EscalationNotification>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EscalateOverdueTicketsAsync_PassesCancellationTokenToDependencies()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = Substitute.For<ITicketRepository>();
        var notifications = Substitute.For<IEscalationNotificationRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();

        var overdue = new Ticket("Overdue", "Açıklama", TicketPriority.High, fakeTime);
        fakeTime.Advance(TimeSpan.FromHours(9));

        repository
            .GetOverdueUnescalatedAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Ticket>>(new List<Ticket> { overdue }));

        var service = new EscalationService(repository, notifications, unitOfWork, fakeTime);

        using var cts = new CancellationTokenSource();

        // Act
        await service.EscalateOverdueTicketsAsync(batchSize: 100, cts.Token);

        // Assert
        await repository.Received(1).GetOverdueUnescalatedAsync(Arg.Any<DateTimeOffset>(), 100, cts.Token);
        await unitOfWork.Received(1).SaveChangesAsync(cts.Token);
    }
}