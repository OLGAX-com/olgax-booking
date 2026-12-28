using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class StaffAvailabilityExceptionConfiguration : IEntityTypeConfiguration<StaffAvailabilityException>
{
    public void Configure(EntityTypeBuilder<StaffAvailabilityException> builder)
    {
        builder.ToTable("staff_availability_exceptions", table =>
        {
            table.HasCheckConstraint(
                "ck_staff_availability_exceptions_time_order",
                "end_at > start_at");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_staff_availability_exceptions");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.StaffMemberId)
            .IsRequired();

        builder.Property(x => x.StartAt)
            .IsRequired();

        builder.Property(x => x.EndAt)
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
            .HasConstraintName("fk_staff_availability_exceptions_business_id");

        builder.HasOne(x => x.StaffMember)
            .WithMany(s => s.AvailabilityExceptions)
            .HasPrincipalKey(s => new { s.BusinessId, s.Id })
            .HasForeignKey(x => new { x.BusinessId, x.StaffMemberId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_staff_availability_exceptions_staff_member");

        builder.HasIndex(x => new { x.BusinessId, x.StaffMemberId, x.StartAt, x.EndAt })
            .HasDatabaseName("ix_staff_availability_exceptions_staff_window");

        builder.HasIndex(x => new { x.BusinessId, x.StaffMemberId, x.ExceptionType, x.StartAt, x.EndAt })
            .IsUnique()
            .HasDatabaseName("uq_staff_availability_exceptions_exact_window");
    }
}

