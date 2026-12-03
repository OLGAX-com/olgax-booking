using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class StaffScheduleConfiguration : IEntityTypeConfiguration<StaffSchedule>
{
    public void Configure(EntityTypeBuilder<StaffSchedule> builder)
    {
        builder.ToTable("staff_schedules", table =>
        {
            table.HasCheckConstraint(
                "ck_staff_schedules_day_of_week",
                "day_of_week BETWEEN 0 AND 6");

            table.HasCheckConstraint(
                "ck_staff_schedules_time_order",
                "start_time < end_time");

            table.HasCheckConstraint(
                "ck_staff_schedules_effective_dates",
                "effective_from IS NULL OR effective_to IS NULL OR effective_from <= effective_to");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_staff_schedules");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.StaffMemberId)
            .IsRequired();

        builder.Property(x => x.DayOfWeek)
            .IsRequired();

        builder.Property(x => x.StartTime)
            .IsRequired();

        builder.Property(x => x.EndTime)
            .IsRequired();

        builder.Property(x => x.EffectiveFrom)
            .IsRequired(false);

        builder.Property(x => x.EffectiveTo)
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
            .HasConstraintName("fk_staff_schedules_business_id");

        builder.HasOne(x => x.StaffMember)
            .WithMany(s => s.StaffSchedules)
            .HasPrincipalKey(s => new { s.BusinessId, s.Id })
            .HasForeignKey(x => new { x.BusinessId, x.StaffMemberId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_staff_schedules_staff_member");

        builder.HasIndex(x => new { x.BusinessId, x.StaffMemberId, x.DayOfWeek })
            .HasDatabaseName("ix_staff_schedules_business_staff_day");
    }
}

