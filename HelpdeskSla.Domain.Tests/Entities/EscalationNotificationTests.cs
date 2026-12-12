using HelpdeskSla.Domain.Entities;
using HelpdeskSla.Domain.Enums;

namespace HelpdeskSla.Domain.Tests.Entities;

public class EscalationNotificationTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 1, 19, 0, 0, TimeSpan.Zero);

    private static EscalationNotification CreateNotification()
    {
        var ticket = new Ticket("Sunucu çalışmıyor", "Açıklama", TicketPriority.High);
        return new EscalationNotification(ticket, CreatedAt);
    }

    [Fact]
    public void Constructor_NewNotification_IsPendingWithNoAttempts()
    {
        var notification = CreateNotification();

        Assert.False(notification.IsSent);
        Assert.Null(notification.SentAt);
        Assert.Equal(0, notification.AttemptCount);
        Assert.Null(notification.LastError);
        Assert.Equal(CreatedAt, notification.CreatedAt);
    }

    [Fact]
    public void Constructor_NullTicket_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new EscalationNotification(null!, CreatedAt));

        Assert.Equal("ticket", exception.ParamName);
    }

    [Fact]
    public void MarkSent_CalledTwice_KeepsFirstSentTime()
    {
        var notification = CreateNotification();
        var first = CreatedAt.AddMinutes(1);

        notification.MarkSent(first);
        notification.MarkSent(CreatedAt.AddMinutes(5));

        Assert.Equal(first, notification.SentAt);
    }

    [Fact]
    public void RecordFailure_IncrementsAttemptsAndStoresError()
    {
        var notification = CreateNotification();

        notification.RecordFailure("Timeout");
        notification.RecordFailure("Connection refused");

        Assert.Equal(2, notification.AttemptCount);
        Assert.Equal("Connection refused", notification.LastError);
        Assert.False(notification.IsSent);
    }

    [Fact]
    public void RecordFailure_LongError_IsTruncatedToColumnLength()
    {
        var notification = CreateNotification();
        var longError = new string('x', EscalationNotification.MaxErrorLength + 500);

        notification.RecordFailure(longError);

        Assert.Equal(EscalationNotification.MaxErrorLength, notification.LastError!.Length);
    }

    [Fact]
    public void MarkSent_AfterFailure_ClearsLastError()
    {
        var notification = CreateNotification();

        notification.RecordFailure("Timeout");
        notification.MarkSent(CreatedAt.AddMinutes(2));

        Assert.True(notification.IsSent);
        Assert.Null(notification.LastError);
        Assert.Equal(1, notification.AttemptCount);
    }
}