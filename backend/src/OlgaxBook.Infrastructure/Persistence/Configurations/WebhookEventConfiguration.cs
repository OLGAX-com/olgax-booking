using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.Integrations.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class WebhookEventConfiguration : IEntityTypeConfiguration<WebhookEvent>
{
    public void Configure(EntityTypeBuilder<WebhookEvent> builder)
    {
        builder.ToTable("webhook_events");

        builder.HasKey(x => x.Id)
            .HasName("pk_webhook_events");

        builder.Property(x => x.BusinessId)
            .IsRequired(false);

        builder.Property(x => x.PaymentId)
            .IsRequired(false);

        builder.Property(x => x.Provider)
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(x => x.ProviderEventId)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.EventType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.Payload)
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(x => x.FailureReason)
            .HasMaxLength(500)
            .IsRequired(false);

        builder.Property(x => x.ReceivedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.ProcessedAt)
            .IsRequired(false);

        builder.HasOne(x => x.Business)
            .WithMany()
            .HasForeignKey(x => x.BusinessId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_webhook_events_business_id");

        builder.HasOne(x => x.Payment)
            .WithMany()
            .HasForeignKey(x => x.PaymentId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_webhook_events_payment_id");

        builder.HasIndex(x => new { x.Provider, x.ProviderEventId })
            .IsUnique()
            .HasDatabaseName("uq_webhook_events_provider_event_id");

        builder.HasIndex(x => new { x.BusinessId, x.ReceivedAt })
            .HasDatabaseName("ix_webhook_events_business_received_at");
    }
}
