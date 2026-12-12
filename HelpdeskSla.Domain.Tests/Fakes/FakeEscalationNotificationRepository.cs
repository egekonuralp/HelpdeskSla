using HelpdeskSla.Application.Interfaces;
using HelpdeskSla.Domain.Entities;

namespace HelpdeskSla.Domain.Tests.Fakes;

public sealed class FakeEscalationNotificationRepository : IEscalationNotificationRepository
{
    public List<EscalationNotification> Notifications { get; } = new();

    public Task AddAsync(EscalationNotification notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        cancellationToken.ThrowIfCancellationRequested();

        Notifications.Add(notification);

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EscalationNotification>> GetPendingAsync(int maxAttempts, int batchSize, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<EscalationNotification> result = Notifications
            .Where(notification => !notification.IsSent)
            .Where(notification => notification.AttemptCount < maxAttempts)
            .OrderBy(notification => notification.CreatedAt)
            .Take(batchSize)
            .ToList();

        return Task.FromResult(result);
    }
}