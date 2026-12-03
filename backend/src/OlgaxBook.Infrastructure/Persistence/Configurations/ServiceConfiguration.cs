using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> builder)
    {
        builder.ToTable("services", table =>
        {
            table.HasCheckConstraint(
                "ck_services_duration_positive",
                "duration_minutes > 0");

            table.HasCheckConstraint(
                "ck_services_price_non_negative",
                "price >= 0");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_services");

        builder.HasAlternateKey(x => new { x.BusinessId, x.Id })
            .HasName("uq_services_business_id_id");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Description)
            .IsRequired(false);

        builder.Property(x => x.DurationMinutes)
            .IsRequired();

        builder.Property(x => x.Price)
            .HasPrecision(12, 2)
            .IsRequired();

        builder.Property(x => x.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany(b => b.Services)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_services_business_id");

        builder.HasIndex(x => new { x.BusinessId, x.IsActive })
            .HasDatabaseName("ix_services_business_id_is_active");
    }
}

