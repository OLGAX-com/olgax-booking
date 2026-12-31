
using Microsoft.EntityFrameworkCore;

using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public static class EnumConfigurations
{
    public static void ConfigureEnums(ModelBuilder modelBuilder)
    {
        // Business Memberships
        modelBuilder.Entity<BusinessMembership>(entity =>
        {
            entity.Property(x => x.Role)
                .HasConversion(new EnumSnakeCaseConverter<BusinessRole>())
                .HasMaxLength(20);

            entity.Property(x => x.Status)
                .HasConversion(new EnumSnakeCaseConverter<BusinessMembershipStatus>())
                .HasMaxLength(20)
                .HasDefaultValue(BusinessMembershipStatus.Active);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "ck_business_memberships_role",
                    "role IN ('owner', 'admin', 'staff')");

                table.HasCheckConstraint(
                    "ck_business_memberships_status",
                    "status IN ('active', 'suspended', 'revoked')");
            });
        });

        // Business Invitations
        modelBuilder.Entity<BusinessInvitation>(entity =>
        {
            entity.Property(x => x.Role)
                .HasConversion(new EnumSnakeCaseConverter<BusinessRole>())
                .HasMaxLength(20);

            entity.Property(x => x.Status)
                .HasConversion(new EnumSnakeCaseConverter<BusinessInvitationStatus>())
                .HasMaxLength(20)
                .HasDefaultValue(BusinessInvitationStatus.Pending);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "ck_business_invitations_role",
                    "role IN ('owner', 'admin', 'staff')");

                table.HasCheckConstraint(
                    "ck_business_invitations_status",
                    "status IN ('pending', 'accepted', 'revoked', 'expired')");
            });
        });

        // Staff Availability Exceptions
        modelBuilder.Entity<StaffAvailabilityException>(entity =>
        {
            entity.Property(x => x.ExceptionType)
                .HasConversion(new EnumSnakeCaseConverter<StaffAvailabilityExceptionType>())
                .HasMaxLength(30);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "ck_staff_availability_exceptions_type",
                    "exception_type IN ('blocked', 'extra_availability')");
            });
        });

        // Appointments
        modelBuilder.Entity<Appointment>(entity =>
        {
            entity.Property(x => x.Status)
                .HasConversion(new EnumSnakeCaseConverter<AppointmentStatus>())
                .HasMaxLength(20)
                .HasDefaultValue(AppointmentStatus.Pending);

            entity.Property(x => x.BookingSource)
                .HasConversion(new EnumSnakeCaseConverter<BookingSource>())
                .HasMaxLength(30);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "ck_appointments_status",
                    "status IN ('pending', 'confirmed', 'completed', 'cancelled', 'no_show')");

                table.HasCheckConstraint(
                    "ck_appointments_booking_source",
                    "booking_source IN ('public_booking', 'internal_staff')");
            });
        });

        // Payments
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.Property(x => x.PaymentType)
                .HasConversion(new EnumSnakeCaseConverter<PaymentType>())
                .HasMaxLength(20);

            entity.Property(x => x.PaymentStatus)
                .HasConversion(new EnumSnakeCaseConverter<PaymentTransactionStatus>())
                .HasMaxLength(20);

            entity.Property(x => x.PaymentMethod)
                .HasConversion(new EnumSnakeCaseConverter<PaymentMethod>())
                .HasMaxLength(30);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "ck_payments_type",
                    "payment_type IN ('full', 'deposit', 'balance')");

                table.HasCheckConstraint(
                    "ck_payments_status",
                    "payment_status IN ('pending', 'succeeded', 'failed', 'cancelled')");

                table.HasCheckConstraint(
                    "ck_payments_method",
                    "payment_method IN ('cash', 'card_terminal', 'bank_transfer', 'online_gateway')");
            });
        });

        // Payment Checkout Sessions (Post-MVP M4-F07 / T-M4P01-1)
        modelBuilder.Entity<PaymentCheckoutSession>(entity =>
        {
            entity.Property(x => x.PaymentType)
                .HasConversion(new EnumSnakeCaseConverter<PaymentType>())
                .HasMaxLength(20);

            entity.Property(x => x.Status)
                .HasConversion(new EnumSnakeCaseConverter<PaymentCheckoutSessionStatus>())
                .HasMaxLength(20);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "ck_payment_checkout_sessions_type",
                    "payment_type IN ('full', 'deposit', 'balance')");

                table.HasCheckConstraint(
                    "ck_payment_checkout_sessions_status",
                    "status IN ('open', 'completed', 'failed', 'expired', 'cancelled')");
            });
        });

        // Webhook Events (Post-MVP M4-F08 / T-M4P01-1)
        modelBuilder.Entity<WebhookEvent>(entity =>
        {
            entity.Property(x => x.ProcessingStatus)
                .HasConversion(new EnumSnakeCaseConverter<WebhookProcessingStatus>())
                .HasMaxLength(20);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "ck_webhook_events_processing_status",
                    "processing_status IN ('pending', 'processed', 'ignored', 'failed')");
            });
        });

        // Refunds
        modelBuilder.Entity<Refund>(entity =>
        {
            entity.Property(x => x.Status)
                .HasConversion(new EnumSnakeCaseConverter<RefundStatus>())
                .HasMaxLength(20);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "ck_refunds_status",
                    "status IN ('pending', 'succeeded', 'failed')");
            });
        });

        // Notifications
        modelBuilder.Entity<Notification>(entity =>
        {
            entity.Property(x => x.Channel)
                .HasConversion(new EnumSnakeCaseConverter<NotificationChannel>())
                .HasMaxLength(20)
                .HasDefaultValue(NotificationChannel.Email);

            entity.Property(x => x.NotificationType)
                .HasConversion(new EnumSnakeCaseConverter<NotificationType>())
                .HasMaxLength(50);

            entity.Property(x => x.Status)
                .HasConversion(new EnumSnakeCaseConverter<NotificationStatus>())
                .HasMaxLength(20);

            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "ck_notifications_channel",
                    "channel IN ('email')");

                table.HasCheckConstraint(
                    "ck_notifications_type",
                    "notification_type IN ('appointment_confirmation', 'appointment_rescheduled', 'appointment_cancelled', 'appointment_reminder', 'member_invitation')");

                table.HasCheckConstraint(
                    "ck_notifications_status",
                    "status IN ('pending', 'scheduled', 'sent', 'failed', 'cancelled')");
            });
        });
    }
}
