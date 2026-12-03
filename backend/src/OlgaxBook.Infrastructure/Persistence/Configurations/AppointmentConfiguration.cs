using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.Booking.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("appointments", table =>
        {
            table.HasCheckConstraint(
                "ck_appointments_time_order",
                "end_at > start_at");

            table.HasCheckConstraint(
                "ck_appointments_currency_format",
                "currency ~ '^[A-Z]{3}$'");

            table.HasCheckConstraint(
                "ck_appointments_total_non_negative",
                "total_amount >= 0");

            table.HasCheckConstraint(
                "ck_appointments_cancelled_at",
                "(status = 'cancelled' AND cancelled_at IS NOT NULL) OR (status <> 'cancelled' AND cancelled_at IS NULL)");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_appointments");

        builder.HasAlternateKey(x => new { x.BusinessId, x.Id })
            .HasName("uq_appointments_business_id_id");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.BusinessCustomerId)
            .IsRequired();

        builder.Property(x => x.StartAt)
            .IsRequired();

        builder.Property(x => x.EndAt)
            .IsRequired();

        builder.Property(x => x.Currency)
            .HasColumnType("char(3)")
            .HasMaxLength(3)
            .IsFixedLength()
            .IsRequired();

        builder.Property(x => x.TotalAmount)
            .HasPrecision(12, 2)
            .IsRequired();

        builder.Property(x => x.CustomerNotes)
            .IsRequired(false);

        builder.Property(x => x.CancellationReason)
            .IsRequired(false);

        builder.Property(x => x.CancelledAt)
            .IsRequired(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany(b => b.Appointments)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_appointments_business_id");

        builder.HasOne(x => x.BusinessCustomer)
            .WithMany(c => c.Appointments)
            .HasPrincipalKey(c => new { c.BusinessId, c.Id })
            .HasForeignKey(x => new { x.BusinessId, x.BusinessCustomerId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_appointments_business_customer");

        builder.HasIndex(x => new { x.BusinessId, x.StartAt, x.Id })
            .HasDatabaseName("ix_appointments_business_start");

        builder.HasIndex(x => new { x.BusinessId, x.Status, x.StartAt })
            .HasDatabaseName("ix_appointments_business_status_start");

        builder.HasIndex(x => new { x.BusinessId, x.BusinessCustomerId, x.StartAt })
            .HasDatabaseName("ix_appointments_business_customer");
    }
}

