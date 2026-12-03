using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.BusinessManagement.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class BusinessOperatingHoursConfiguration : IEntityTypeConfiguration<BusinessOperatingHours>
{
    public void Configure(EntityTypeBuilder<BusinessOperatingHours> builder)
    {
        builder.ToTable("business_operating_hours", table =>
        {
            table.HasCheckConstraint(
                "ck_business_operating_hours_day_of_week",
                "day_of_week BETWEEN 0 AND 6");

            table.HasCheckConstraint(
                "ck_business_operating_hours_time_order",
                "start_time < end_time");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_business_operating_hours");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.DayOfWeek)
            .IsRequired();

        builder.Property(x => x.StartTime)
            .IsRequired();

        builder.Property(x => x.EndTime)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany(b => b.OperatingHours)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_operating_hours_business_id");

        builder.HasIndex(x => new { x.BusinessId, x.DayOfWeek, x.StartTime })
            .HasDatabaseName("ix_business_operating_hours_business_day");
    }
}

