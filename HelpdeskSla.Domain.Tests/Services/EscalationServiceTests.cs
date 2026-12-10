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
        var unitOfWork = new FakeUnitOfWork();
        var service = new EscalationService(repository, unitOfWork, fakeTime);

        var overdue1 = new Ticket(
            "Overdue 1",
            "Açıklama",
            TicketPriority.High,
            fakeTime);

        var overdue2 = new Ticket(
            "Overdue 2",
            "Açıklama",
            TicketPriority.Critical,
            fakeTime);

        var notOverdue = new Ticket(
            "Not overdue",
            "Açıklama",
            TicketPriority.Low,
            fakeTime);

        repository.Add(overdue1);
        repository.Add(overdue2);
        repository.Add(notOverdue);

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
        var unitOfWork = new FakeUnitOfWork();
        var service = new EscalationService(repository, unitOfWork, fakeTime);

        var notOverdue = new Ticket(
            "Not overdue",
            "Açıklama",
            TicketPriority.Low,
            fakeTime);

        repository.Add(notOverdue);

        fakeTime.Advance(TimeSpan.FromHours(9));

        // Act
        var count = await service.EscalateOverdueTicketsAsync(batchSize: 100);

        // Assert
        Assert.Equal(0, count);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task EscalateOverdueTicketsAsync_UsesCurrentTimeAsEscalationTime()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new EscalationService(repository, unitOfWork, fakeTime);

        var overdue = new Ticket(
            "Overdue 1",
            "Açıklama",
            TicketPriority.High,
            fakeTime);

        repository.Add(overdue);

        fakeTime.Advance(TimeSpan.FromHours(9));

        // Act
        var count = await service.EscalateOverdueTicketsAsync(batchSize: 100);

        // Assert
        Assert.Equal(StartTime.AddHours(9), overdue.EscalatedAt);
    }
}