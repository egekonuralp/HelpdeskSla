using HelpdeskSla.Application.Interfaces;
using HelpdeskSla.Domain.Entities;

namespace HelpdeskSla.Application.Services;

public sealed class EscalationService
{
    private readonly ITicketRepository _repository;
    private readonly IEscalationNotificationRepository _notificationRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public EscalationService(ITicketRepository repository, IEscalationNotificationRepository notificationRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _notificationRepository = notificationRepository ?? throw new ArgumentNullException(nameof(notificationRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<int> EscalateOverdueTicketsAsync(int batchSize, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();

        var tickets = await _repository.GetOverdueUnescalatedAsync(now, batchSize, cancellationToken);

        if (tickets.Count == 0)
        {
            return 0;
        }

        foreach (var ticket in tickets)
        {
            ticket.Escalate(now);

            await _notificationRepository.AddAsync(new EscalationNotification(ticket, now), cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return tickets.Count;
    }
}