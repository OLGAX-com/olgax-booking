using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.BusinessManagement.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class BusinessHolidayConfiguration : IEntityTypeConfiguration<BusinessHoliday>
{
    public void Configure(EntityTypeBuilder<BusinessHoliday> builder)
    {
        builder.ToTable("business_holidays");

        builder.HasKey(x => x.Id)
            .HasName("pk_business_holidays");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.Date)
            .IsRequired();

        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany(b => b.Holidays)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_holidays_business_id");

        builder.HasIndex(x => new { x.BusinessId, x.Date })
            .IsUnique()
            .HasDatabaseName("uq_business_holidays_business_id_date");
    }
}

