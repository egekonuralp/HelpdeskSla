using HelpdeskSla.Application.Interfaces;
using HelpdeskSla.Domain.Entities;
using HelpdeskSla.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpdeskSla.Infrastructure.Repositories;

public class EfEscalationNotificationRepository : IEscalationNotificationRepository
{
    private readonly HelpdeskDbContext _context;

    public EfEscalationNotificationRepository(HelpdeskDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task AddAsync(EscalationNotification notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);

        await _context.EscalationNotifications.AddAsync(notification, cancellationToken);
    }

    public async Task<IReadOnlyList<EscalationNotification>> GetPendingAsync(int maxAttempts, int batchSize, CancellationToken cancellationToken = default)
    {
        if (maxAttempts <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts));
        }

        if (batchSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(batchSize));
        }

        return await _context.EscalationNotifications
            .Include(notification => notification.Ticket)
            .Where(notification => notification.SentAt == null)
            .Where(notification => notification.AttemptCount < maxAttempts)
            .OrderBy(notification => notification.CreatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }
}