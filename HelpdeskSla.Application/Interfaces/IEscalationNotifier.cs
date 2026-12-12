using HelpdeskSla.Domain.Entities;

namespace HelpdeskSla.Application.Interfaces;

public interface IEscalationNotifier
{
    Task NotifyAsync(Ticket ticket, CancellationToken cancellationToken = default);
}