using HelpdeskSla.Application.Interfaces;
using HelpdeskSla.Domain.Entities;

namespace HelpdeskSla.Domain.Tests.Fakes;

public sealed class FakeEscalationNotifier : IEscalationNotifier
{
    public List<Ticket> SentTickets { get; } = new();

    public HashSet<Ticket> FailFor { get; } = new();

    public Task NotifyAsync(Ticket ticket, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (FailFor.Contains(ticket))
        {
            throw new InvalidOperationException("SMTP server did not respond.");
        }

        SentTickets.Add(ticket);

        return Task.CompletedTask;
    }
}