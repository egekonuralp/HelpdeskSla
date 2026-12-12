using HelpdeskSla.Application.Interfaces;

namespace HelpdeskSla.Application.Services;

public sealed class EscalationNotificationDispatcher
{
    private readonly IEscalationNotificationRepository _notificationRepository;
    private readonly IEscalationNotifier _notifier;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public EscalationNotificationDispatcher(
        IEscalationNotificationRepository notificationRepository,
        IEscalationNotifier notifier,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _notificationRepository = notificationRepository ?? throw new ArgumentNullException(nameof(notificationRepository));
        _notifier = notifier ?? throw new ArgumentNullException(nameof(notifier));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<int> DispatchPendingAsync(int maxAttempts, int batchSize, CancellationToken cancellationToken = default)
    {
        var pending = await _notificationRepository.GetPendingAsync(maxAttempts, batchSize, cancellationToken);

        if (pending.Count == 0)
        {
            return 0;
        }

        var sentCount = 0;

        foreach (var notification in pending)
        {
            try
            {
                await _notifier.NotifyAsync(notification.Ticket, cancellationToken);

                notification.MarkSent(_timeProvider.GetUtcNow());
                sentCount++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                notification.RecordFailure(ex.Message);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return sentCount;
    }
}