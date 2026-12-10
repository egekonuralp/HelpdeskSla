using HelpdeskSla.Application.Interfaces;

namespace HelpdeskSla.Application.Services;

public sealed class EscalationService
{
    private readonly ITicketRepository _repository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public EscalationService(ITicketRepository repository, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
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
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return tickets.Count;
    }
}