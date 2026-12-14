using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class BusinessAuditLogConfiguration : IEntityTypeConfiguration<BusinessAuditLog>
{
    public void Configure(EntityTypeBuilder<BusinessAuditLog> builder)
    {
        builder.ToTable("business_audit_logs");

        builder.HasKey(x => x.Id)
            .HasName("pk_business_audit_logs");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.ActorUserId)
            .IsRequired(false);

        builder.Property(x => x.Action)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.EntityType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.EntityId)
            .IsRequired(false);

        builder.Property(x => x.Metadata)
            .HasColumnType("jsonb")
            .IsRequired(false);

        builder.Property(x => x.OccurredAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany(b => b.AuditLogs)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_audit_logs_business_id");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_audit_logs_actor_user_id");

        builder.HasIndex(x => new { x.BusinessId, x.OccurredAt, x.Id })
            .IsDescending(false, true, false)
            .HasDatabaseName("ix_business_audit_logs_business_occurred");

        builder.HasIndex(x => new { x.BusinessId, x.EntityType, x.EntityId, x.OccurredAt })
            .IsDescending(false, false, false, true)
            .HasDatabaseName("ix_business_audit_logs_business_entity");
    }
}

