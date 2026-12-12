using HelpdeskSla.Domain.Entities;

namespace HelpdeskSla.Application.Interfaces;

public interface IEscalationNotificationRepository
{
    Task AddAsync(EscalationNotification notification, CancellationToken cancellationToken = default);

    Task <IReadOnlyList<EscalationNotification>> GetPendingAsync(int maxAttempts, int batchSize, CancellationToken cancellationToken = default);
}