using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.Booking.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class AppointmentServiceConfiguration : IEntityTypeConfiguration<AppointmentService>
{
    public void Configure(EntityTypeBuilder<AppointmentService> builder)
    {
        builder.ToTable("appointment_services", table =>
        {
            table.HasCheckConstraint(
                "ck_appointment_services_time_order",
                "end_at > start_at");

            table.HasCheckConstraint(
                "ck_appointment_services_sequence_positive",
                "sequence_order > 0");

            table.HasCheckConstraint(
                "ck_appointment_services_duration_positive",
                "duration_minutes_snapshot > 0");

            table.HasCheckConstraint(
                "ck_appointment_services_price_non_negative",
                "unit_price_snapshot >= 0");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_appointment_services");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.AppointmentId)
            .IsRequired();

        builder.Property(x => x.ServiceId)
            .IsRequired();

        builder.Property(x => x.StaffMemberId)
            .IsRequired();

        builder.Property(x => x.SequenceOrder)
            .IsRequired();

        builder.Property(x => x.ServiceNameSnapshot)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.DurationMinutesSnapshot)
            .IsRequired();

        builder.Property(x => x.UnitPriceSnapshot)
            .HasPrecision(12, 2)
            .IsRequired();

        builder.Property(x => x.StartAt)
            .IsRequired();

        builder.Property(x => x.EndAt)
            .IsRequired();

        builder.HasOne(x => x.Business)
            .WithMany()
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_appointment_services_business_id");

        builder.HasOne(x => x.Appointment)
            .WithMany(a => a.AppointmentServices)
            .HasPrincipalKey(a => new { a.BusinessId, a.Id })
            .HasForeignKey(x => new { x.BusinessId, x.AppointmentId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_appointment_services_appointment");

        builder.HasOne(x => x.Service)
            .WithMany()
            .HasPrincipalKey(s => new { s.BusinessId, s.Id })
            .HasForeignKey(x => new { x.BusinessId, x.ServiceId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_appointment_services_service");

        builder.HasOne(x => x.StaffMember)
            .WithMany()
            .HasPrincipalKey(s => new { s.BusinessId, s.Id })
            .HasForeignKey(x => new { x.BusinessId, x.StaffMemberId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_appointment_services_staff_member");

        builder.HasIndex(x => new { x.AppointmentId, x.SequenceOrder })
            .IsUnique()
            .HasDatabaseName("uq_appointment_services_appointment_sequence");

        builder.HasIndex(x => new { x.BusinessId, x.AppointmentId, x.SequenceOrder })
            .HasDatabaseName("ix_appointment_services_business_appointment");

        builder.HasIndex(x => new { x.BusinessId, x.StaffMemberId, x.StartAt, x.EndAt })
            .HasDatabaseName("ix_appointment_services_staff_window");

        builder.HasIndex(x => new { x.BusinessId, x.ServiceId })
            .HasDatabaseName("ix_appointment_services_business_service");
    }
}

