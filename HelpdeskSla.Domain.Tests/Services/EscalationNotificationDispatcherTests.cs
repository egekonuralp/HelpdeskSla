using HelpdeskSla.Application.Services;
using HelpdeskSla.Domain.Entities;
using HelpdeskSla.Domain.Enums;
using HelpdeskSla.Domain.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace HelpdeskSla.Domain.Tests.Services;

public class EscalationNotificationDispatcherTests
{
    private static readonly DateTimeOffset StartTime = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static EscalationNotification CreatePending(string title, FakeTimeProvider fakeTime)
    {
        var ticket = new Ticket(title, "Açıklama", TicketPriority.High, fakeTime);
        return new EscalationNotification(ticket, fakeTime.GetUtcNow());
    }

    [Fact]
    public async Task DispatchPendingAsync_PendingNotifications_SendsMarksSentAndSavesOnce()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeEscalationNotificationRepository();
        var notifier = new FakeEscalationNotifier();
        var unitOfWork = new FakeUnitOfWork();
        var dispatcher = new EscalationNotificationDispatcher(repository, notifier, unitOfWork, fakeTime);

        var first = CreatePending("First", fakeTime);
        var second = CreatePending("Second", fakeTime);
        repository.Notifications.Add(first);
        repository.Notifications.Add(second);

        fakeTime.Advance(TimeSpan.FromMinutes(1));

        // Act
        var sent = await dispatcher.DispatchPendingAsync(maxAttempts: 5, batchSize: 100);

        // Assert
        Assert.Equal(2, sent);
        Assert.Equal(2, notifier.SentTickets.Count);
        Assert.Equal(StartTime.AddMinutes(1), first.SentAt);
        Assert.Equal(StartTime.AddMinutes(1), second.SentAt);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task DispatchPendingAsync_OneFails_RecordsFailureAndStillSendsOthers()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeEscalationNotificationRepository();
        var notifier = new FakeEscalationNotifier();
        var unitOfWork = new FakeUnitOfWork();
        var dispatcher = new EscalationNotificationDispatcher(repository, notifier, unitOfWork, fakeTime);

        var failing = CreatePending("Failing", fakeTime);
        var healthy = CreatePending("Healthy", fakeTime);
        repository.Notifications.Add(failing);
        repository.Notifications.Add(healthy);

        notifier.FailFor.Add(failing.Ticket);

        // Act
        var sent = await dispatcher.DispatchPendingAsync(maxAttempts: 5, batchSize: 100);

        // Assert
        Assert.Equal(1, sent);
        Assert.True(healthy.IsSent);

        Assert.False(failing.IsSent);
        Assert.Equal(1, failing.AttemptCount);
        Assert.Equal("SMTP server did not respond.", failing.LastError);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task DispatchPendingAsync_ReachedMaxAttempts_IsNotRetried()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeEscalationNotificationRepository();
        var notifier = new FakeEscalationNotifier();
        var unitOfWork = new FakeUnitOfWork();
        var dispatcher = new EscalationNotificationDispatcher(repository, notifier, unitOfWork, fakeTime);

        var notification = CreatePending("Always failing", fakeTime);
        repository.Notifications.Add(notification);
        notifier.FailFor.Add(notification.Ticket);

        // Act
        await dispatcher.DispatchPendingAsync(maxAttempts: 3, batchSize: 100);
        await dispatcher.DispatchPendingAsync(maxAttempts: 3, batchSize: 100);
        await dispatcher.DispatchPendingAsync(maxAttempts: 3, batchSize: 100);
        var fourthRun = await dispatcher.DispatchPendingAsync(maxAttempts: 3, batchSize: 100);

        // Assert
        Assert.Equal(3, notification.AttemptCount);
        Assert.Equal(0, fourthRun);
        Assert.Equal(3, unitOfWork.SaveChangesCallCount);   
    }

    [Fact]
    public async Task DispatchPendingAsync_NothingPending_ReturnsZeroWithoutSaving()
    {
        // Arrange
        var repository = new FakeEscalationNotificationRepository();
        var notifier = new FakeEscalationNotifier();
        var unitOfWork = new FakeUnitOfWork();
        var dispatcher = new EscalationNotificationDispatcher(repository, notifier, unitOfWork, TimeProvider.System);

        // Act
        var sent = await dispatcher.DispatchPendingAsync(maxAttempts: 5, batchSize: 100);

        // Assert
        Assert.Equal(0, sent);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task DispatchPendingAsync_AlreadySent_IsNotSentAgain()
    {
        // Arrange
        var fakeTime = new FakeTimeProvider(StartTime);
        var repository = new FakeEscalationNotificationRepository();
        var notifier = new FakeEscalationNotifier();
        var unitOfWork = new FakeUnitOfWork();
        var dispatcher = new EscalationNotificationDispatcher(repository, notifier, unitOfWork, fakeTime);

        repository.Notifications.Add(CreatePending("Once", fakeTime));

        await dispatcher.DispatchPendingAsync(maxAttempts: 5, batchSize: 100);

        // Act
        var secondRun = await dispatcher.DispatchPendingAsync(maxAttempts: 5, batchSize: 100);

        // Assert
        Assert.Equal(0, secondRun);
        Assert.Single(notifier.SentTickets);
    }
}