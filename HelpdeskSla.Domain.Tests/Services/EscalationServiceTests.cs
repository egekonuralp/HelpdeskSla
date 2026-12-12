using HelpdeskSla.Application.Services;
using HelpdeskSla.Domain.Entities;
using HelpdeskSla.Domain.Enums;
using HelpdeskSla.Domain.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace HelpdeskSla.Domain.Tests.Services;

public class EscalationServiceTests
{
    private static readonly DateTimeOffset StartTime = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task EscalateOverdueTicketsAsync_OverdueTickets_EscalatesAndSavesOnce()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeTicketRepository();
        var notifications = new FakeEscalationNotificationRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new EscalationService(repository, notifications, unitOfWork, fakeTime);

        var overdue1 = new Ticket("Overdue 1", "Açıklama", TicketPriority.High, fakeTime);
        var overdue2 = new Ticket("Overdue 2", "Açıklama", TicketPriority.Critical, fakeTime);
        var notOverdue = new Ticket("Not overdue", "Açıklama", TicketPriority.Low, fakeTime);

        repository.Tickets.Add(overdue1);
        repository.Tickets.Add(overdue2);
        repository.Tickets.Add(notOverdue);

        fakeTime.Advance(TimeSpan.FromHours(9));

        // Act
        var count = await service.EscalateOverdueTicketsAsync(batchSize: 100);

        // Assert
        Assert.Equal(2, count);
        Assert.True(overdue1.IsEscalated);
        Assert.True(overdue2.IsEscalated);
        Assert.False(notOverdue.IsEscalated);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task EscalateOverdueTicketsAsync_NoOverdueTickets_ReturnsZeroWithoutSaving()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeTicketRepository();
        var notifications = new FakeEscalationNotificationRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new EscalationService(repository, notifications, unitOfWork, fakeTime);

        repository.Add(new Ticket("Not overdue", "Açıklama", TicketPriority.Low, fakeTime));

        fakeTime.Advance(TimeSpan.FromHours(9));

        // Act
        var count = await service.EscalateOverdueTicketsAsync(batchSize: 100);

        // Assert
        Assert.Equal(0, count);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
        Assert.Empty(notifications.Notifications);
    }

    [Fact]
    public async Task EscalateOverdueTicketsAsync_UsesCurrentTimeAsEscalationTime()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeTicketRepository();
        var notifications = new FakeEscalationNotificationRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new EscalationService(repository, notifications, unitOfWork, fakeTime);

        var overdue = new Ticket("Overdue", "Açıklama", TicketPriority.High, fakeTime);
        repository.Add(overdue);

        fakeTime.Advance(TimeSpan.FromHours(9));

        // Act
        await service.EscalateOverdueTicketsAsync(batchSize: 100);

        // Assert
        Assert.Equal(StartTime.AddHours(9), overdue.EscalatedAt);
    }

    [Fact]
    public async Task EscalateOverdueTicketsAsync_CreatesOnePendingNotificationPerEscalatedTicket()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeTicketRepository();
        var notifications = new FakeEscalationNotificationRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new EscalationService(repository, notifications, unitOfWork, fakeTime);

        var overdue1 = new Ticket("Overdue 1", "Açıklama", TicketPriority.High, fakeTime);
        var overdue2 = new Ticket("Overdue 2", "Açıklama", TicketPriority.Critical, fakeTime);

        repository.Add(overdue1);
        repository.Add(overdue2);

        fakeTime.Advance(TimeSpan.FromHours(9));

        // Act
        await service.EscalateOverdueTicketsAsync(batchSize: 100);

        // Assert
        Assert.Equal(2, notifications.Notifications.Count);
        Assert.Contains(notifications.Notifications, n => n.Ticket == overdue1);
        Assert.Contains(notifications.Notifications, n => n.Ticket == overdue2);
        Assert.All(notifications.Notifications, n =>
        {
            Assert.False(n.IsSent);
            Assert.Equal(StartTime.AddHours(9), n.CreatedAt);
        });

        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task EscalateOverdueTicketsAsync_RunTwice_DoesNotEscalateOrNotifyAgain()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeTicketRepository();
        var notifications = new FakeEscalationNotificationRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new EscalationService(repository, notifications, unitOfWork, fakeTime);

        var overdue = new Ticket("Overdue", "Açıklama", TicketPriority.High, fakeTime);
        repository.Add(overdue);

        fakeTime.Advance(TimeSpan.FromHours(9));
        await service.EscalateOverdueTicketsAsync(batchSize: 100);

        fakeTime.Advance(TimeSpan.FromMinutes(1));   

        // Act
        var secondRun = await service.EscalateOverdueTicketsAsync(batchSize: 100);

        // Assert
        Assert.Equal(0, secondRun);
        Assert.Single(notifications.Notifications);
        Assert.Equal(StartTime.AddHours(9), overdue.EscalatedAt);
    }

    [Fact]
    public async Task EscalateOverdueTicketsAsync_SaveFails_PropagatesException()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeTicketRepository();
        var notifications = new FakeEscalationNotificationRepository();
        var unitOfWork = new ThrowingUnitOfWork();
        var service = new EscalationService(repository, notifications, unitOfWork, fakeTime);

        repository.Add(new Ticket("Overdue", "Açıklama", TicketPriority.High, fakeTime));

        fakeTime.Advance(TimeSpan.FromHours(9));

        // Act & Assert
        await Assert.ThrowsAnyAsync<Exception>(() =>
            service.EscalateOverdueTicketsAsync(batchSize: 100));
    }

    [Fact]
    public void Constructor_NullNotificationRepository_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new EscalationService(new FakeTicketRepository(), null!, new FakeUnitOfWork(), TimeProvider.System));

        Assert.Equal("notificationRepository", exception.ParamName);
    }
}