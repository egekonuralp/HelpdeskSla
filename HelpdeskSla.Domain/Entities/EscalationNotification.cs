namespace HelpdeskSla.Domain.Entities;

public class EscalationNotification
{
    public const int MaxErrorLength = 1000;

    public int Id { get; private set; }

    public int TicketId { get; private set; }

    public Ticket Ticket { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public int AttemptCount { get; private set; }

    public string? LastError { get; private set; }

    public bool IsSent => SentAt.HasValue;

    private EscalationNotification()
    {
        Ticket = null!;
    }

    public EscalationNotification (Ticket ticket, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        Ticket = ticket;
        TicketId = ticket.Id;
        CreatedAt = createdAt;
    }

    public void MarkSent (DateTimeOffset sentAt)
    {
        if (IsSent)
        {
            return;
        }

        SentAt = sentAt;
        LastError = null;
    }

    public void RecordFailure (string error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            throw new ArgumentException("Error message cannot be empty.", nameof(error));
        }

        if (IsSent)
        {
            return;
        }

        AttemptCount++;
        LastError = error.Length > MaxErrorLength
            ? error[..MaxErrorLength]
            : error;
    }
}