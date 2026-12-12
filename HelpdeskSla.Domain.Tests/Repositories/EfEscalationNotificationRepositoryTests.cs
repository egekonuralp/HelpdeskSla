using HelpdeskSla.Application.Services;
using HelpdeskSla.Domain.Entities;
using HelpdeskSla.Domain.Enums;
using HelpdeskSla.Infrastructure.Persistence;
using HelpdeskSla.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace HelpdeskSla.Domain.Tests.Repositories;

public class EfEscalationNotificationRepositoryTests
{
    private static readonly DateTimeOffset StartTime = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static DbContextOptions<HelpdeskDbContext> NewOptions() =>
        new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    [Fact]
    public async Task EscalationService_WithEfCore_SavesEscalationAndNotificationTogether()
    {
        // Arrange
        var options = NewOptions();
        var fakeTime = new FakeTimeProvider(StartTime);

        int ticketId;
        using (var setupContext = new HelpdeskDbContext(options))
        {
            var ticket = new Ticket("Overdue", "Açıklama", TicketPriority.High, fakeTime);
            setupContext.Tickets.Add(ticket);
            await setupContext.SaveChangesAsync();
            ticketId = ticket.Id;
        }

        fakeTime.Advance(TimeSpan.FromHours(9));

        // Act
        using (var context = new HelpdeskDbContext(options))
        {
            var service = new EscalationService(
                new EfTicketRepository(context),
                new EfEscalationNotificationRepository(context),
                new EfUnitOfWork(context),
                fakeTime);

            await service.EscalateOverdueTicketsAsync(batchSize: 100);
        }

        // Assert
        using var verifyContext = new HelpdeskDbContext(options);

        var savedTicket = await verifyContext.Tickets.AsNoTracking().SingleAsync();
        var savedNotification = await verifyContext.EscalationNotifications.AsNoTracking().SingleAsync();

        Assert.Equal(StartTime.AddHours(9), savedTicket.EscalatedAt);
        Assert.Equal(ticketId, savedNotification.TicketId);
        Assert.Null(savedNotification.SentAt);
    }

    [Fact]
    public async Task GetPendingAsync_ReturnsOnlyUnsentUnderAttemptLimit_WithTicketLoaded()
    {
        // Arrange
        var options = NewOptions();
        var fakeTime = new FakeTimeProvider(StartTime);

        var ticket = new Ticket("Overdue", "Açıklama", TicketPriority.High, fakeTime);

        var pending = new EscalationNotification(ticket, StartTime);

        var sent = new EscalationNotification(ticket, StartTime);
        sent.MarkSent(StartTime.AddMinutes(1));

        var exhausted = new EscalationNotification(ticket, StartTime);
        exhausted.RecordFailure("Timeout");
        exhausted.RecordFailure("Timeout");
        exhausted.RecordFailure("Timeout");

        using (var setupContext = new HelpdeskDbContext(options))
        {
            setupContext.EscalationNotifications.AddRange(pending, sent, exhausted);
            await setupContext.SaveChangesAsync();
        }

        // Act
        using var queryContext = new HelpdeskDbContext(options);
        var repository = new EfEscalationNotificationRepository(queryContext);

        var result = await repository.GetPendingAsync(maxAttempts: 3, batchSize: 100);

        // Assert
        var notification = Assert.Single(result);
        Assert.Equal(pending.Id, notification.Id);
        Assert.NotNull(notification.Ticket);                 
        Assert.Equal("Overdue", notification.Ticket.Title);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(5, 0)]
    public async Task GetPendingAsync_InvalidArguments_ThrowsArgumentOutOfRangeException(int maxAttempts, int batchSize)
    {
        using var context = new HelpdeskDbContext(NewOptions());
        var repository = new EfEscalationNotificationRepository(context);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repository.GetPendingAsync(maxAttempts, batchSize));
    }
}