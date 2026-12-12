using HelpdeskSla.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelpdeskSla.Infrastructure.Persistence.Configurations;

public class EscalationNotificationConfiguration : IEntityTypeConfiguration<EscalationNotification>
{
    public void Configure(EntityTypeBuilder<EscalationNotification> builder)
    {
        builder.ToTable("EscalationNotifications");

        builder.HasKey(notification => notification.Id);

        builder.Property(notification => notification.CreatedAt)
            .IsRequired();

        builder.Property(notification => notification.SentAt)
            .IsRequired(false);

        builder.Property(notification => notification.AttemptCount)
            .IsRequired();

        builder.Property(notification => notification.LastError)
            .HasMaxLength(EscalationNotification.MaxErrorLength)
            .IsRequired(false);

        builder.Ignore(notification => notification.IsSent);

        builder.HasOne(notification => notification.Ticket)
            .WithMany()
            .HasForeignKey(notification => notification.TicketId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(notification => notification.SentAt);
    }
}