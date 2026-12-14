using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.Integrations.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("refunds", table =>
        {
            table.HasCheckConstraint(
                "ck_refunds_amount_positive",
                "amount > 0");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_refunds");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.PaymentId)
            .IsRequired();

        builder.Property(x => x.Amount)
            .HasPrecision(12, 2)
            .IsRequired();

        builder.Property(x => x.Reason)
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
            .HasConstraintName("fk_refunds_business_id");

        builder.HasOne(x => x.Payment)
            .WithMany(p => p.Refunds)
            .HasPrincipalKey(p => new { p.BusinessId, p.Id })
            .HasForeignKey(x => new { x.BusinessId, x.PaymentId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_refunds_payment");

        builder.HasIndex(x => new { x.BusinessId, x.PaymentId, x.Status })
            .HasDatabaseName("ix_refunds_business_payment_status");

        builder.HasIndex(x => new { x.BusinessId, x.CreatedAt })
            .HasFilter("status = 'succeeded'")
            .HasDatabaseName("ix_refunds_business_succeeded_created");
    }
}

