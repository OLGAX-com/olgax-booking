using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");

        builder.HasKey(x => x.Id)
            .HasName("pk_notifications");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.AppointmentId)
            .IsRequired(false);

        builder.Property(x => x.UserId)
            .IsRequired(false);

        builder.Property(x => x.BusinessCustomerId)
            .IsRequired(false);

        builder.Property(x => x.Recipient)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.ScheduledAt)
            .IsRequired(false);

        builder.Property(x => x.SentAt)
            .IsRequired(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany(b => b.Notifications)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_notifications_business_id");

        builder.HasOne(x => x.Appointment)
            .WithMany()
            .HasPrincipalKey(a => new { a.BusinessId, a.Id })
            .HasForeignKey(x => new { x.BusinessId, x.AppointmentId })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_notifications_appointment");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_notifications_user_id");

        builder.HasOne(x => x.BusinessCustomer)
            .WithMany()
            .HasPrincipalKey(c => new { c.BusinessId, c.Id })
            .HasForeignKey(x => new { x.BusinessId, x.BusinessCustomerId })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_notifications_business_customer");

        builder.HasIndex(x => new { x.Status, x.ScheduledAt })
            .HasFilter("status = 'scheduled'")
            .HasDatabaseName("ix_notifications_status_scheduled_at");

        builder.HasIndex(x => new { x.BusinessId, x.CreatedAt, x.Id })
            .HasDatabaseName("ix_notifications_business_created");

        builder.HasIndex(x => new { x.BusinessId, x.AppointmentId })
            .HasFilter("appointment_id IS NOT NULL")
            .HasDatabaseName("ix_notifications_business_appointment");
    }
}

