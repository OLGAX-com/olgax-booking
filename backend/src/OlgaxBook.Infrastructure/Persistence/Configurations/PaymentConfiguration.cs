using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.Integrations.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", table =>
        {
            table.HasCheckConstraint(
                "ck_payments_amount_positive",
                "amount > 0");

            table.HasCheckConstraint(
                "ck_payments_currency_format",
                "currency ~ '^[A-Z]{3}$'");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_payments");

        builder.HasAlternateKey(x => new { x.BusinessId, x.Id })
            .HasName("uq_payments_business_id_id");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.AppointmentId)
            .IsRequired();

        builder.Property(x => x.Amount)
            .HasPrecision(12, 2)
            .IsRequired();

        builder.Property(x => x.Currency)
            .HasColumnType("char(3)")
            .HasMaxLength(3)
            .IsFixedLength()
            .IsRequired();

        builder.Property(x => x.Notes)
            .IsRequired(false);

        builder.Property(x => x.PaymentProvider)
            .HasMaxLength(64)
            .IsRequired(false);

        builder.Property(x => x.ProviderReference)
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(x => x.PaidAt)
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
            .HasConstraintName("fk_payments_business_id");

        builder.HasOne(x => x.Appointment)
            .WithMany(a => a.Payments)
            .HasPrincipalKey(a => new { a.BusinessId, a.Id })
            .HasForeignKey(x => new { x.BusinessId, x.AppointmentId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_payments_appointment");

        builder.HasIndex(x => new { x.BusinessId, x.AppointmentId, x.PaymentStatus })
            .HasDatabaseName("ix_payments_business_appointment");

        builder.HasIndex(x => new { x.BusinessId, x.CreatedAt, x.Id })
            .HasDatabaseName("ix_payments_business_created");

        builder.HasIndex(x => new { x.BusinessId, x.PaidAt })
            .HasFilter("payment_status = 'succeeded'")
            .HasDatabaseName("ix_payments_business_paid_at");
    }
}

