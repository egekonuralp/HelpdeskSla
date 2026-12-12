using HelpdeskSla.Application.Interfaces;
using HelpdeskSla.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace HelpdeskSla.Infrastructure.Notifications;

public sealed class LoggingEscalationNotifier : IEscalationNotifier
{
    private readonly ILogger<LoggingEscalationNotifier> _logger;

    public LoggingEscalationNotifier(ILogger<LoggingEscalationNotifier> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task NotifyAsync(Ticket ticket, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        cancellationToken.ThrowIfCancellationRequested();

        _logger.LogWarning(
            "[E-posta simülasyonu] Ticket #{TicketId} '{Title}' SLA süresini aştı. Öncelik: {Priority}, Deadline: {SlaDeadline}, Eskalasyon: {EscalatedAt}",
            ticket.Id,
            ticket.Title,
            ticket.Priority,
            ticket.SlaDeadline,
            ticket.EscalatedAt);

        return Task.CompletedTask;
    }
}