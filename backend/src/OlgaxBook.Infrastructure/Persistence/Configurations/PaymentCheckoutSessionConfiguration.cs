using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.Integrations.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class PaymentCheckoutSessionConfiguration : IEntityTypeConfiguration<PaymentCheckoutSession>
{
    public void Configure(EntityTypeBuilder<PaymentCheckoutSession> builder)
    {
        builder.ToTable("payment_checkout_sessions", table =>
        {
            table.HasCheckConstraint(
                "ck_payment_checkout_sessions_amount_positive",
                "amount > 0");

            table.HasCheckConstraint(
                "ck_payment_checkout_sessions_currency_format",
                "currency ~ '^[A-Z]{3}$'");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_payment_checkout_sessions");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.AppointmentId)
            .IsRequired();

        builder.Property(x => x.PaymentId)
            .IsRequired();

        builder.Property(x => x.Provider)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.ProviderSessionId)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.IdempotencyKey)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.Amount)
            .HasPrecision(12, 2)
            .IsRequired();

        builder.Property(x => x.Currency)
            .HasColumnType("char(3)")
            .HasMaxLength(3)
            .IsFixedLength()
            .IsRequired();

        builder.Property(x => x.CheckoutUrl)
            .HasMaxLength(1024)
            .IsRequired();

        builder.Property(x => x.SessionTokenHash)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.ExpiresAt)
            .IsRequired();

        builder.Property(x => x.CompletedAt)
            .IsRequired(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany()
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_payment_checkout_sessions_business_id");

        builder.HasOne(x => x.Appointment)
            .WithMany()
            .HasPrincipalKey(a => new { a.BusinessId, a.Id })
            .HasForeignKey(x => new { x.BusinessId, x.AppointmentId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_payment_checkout_sessions_appointment");

        builder.HasOne(x => x.Payment)
            .WithMany()
            .HasPrincipalKey(p => new { p.BusinessId, p.Id })
            .HasForeignKey(x => new { x.BusinessId, x.PaymentId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_payment_checkout_sessions_payment");

        builder.HasIndex(x => new { x.Provider, x.ProviderSessionId })
            .IsUnique()
            .HasDatabaseName("uq_payment_checkout_sessions_provider_session_id");

        builder.HasIndex(x => new { x.BusinessId, x.AppointmentId, x.IdempotencyKey })
            .IsUnique()
            .HasDatabaseName("uq_payment_checkout_sessions_idempotency_key");

        builder.HasIndex(x => new { x.BusinessId, x.AppointmentId, x.Status })
            .HasDatabaseName("ix_payment_checkout_sessions_business_appointment_status");
    }
}
