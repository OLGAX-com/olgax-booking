using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class BusinessConfiguration : IEntityTypeConfiguration<Business>
{
    public void Configure(EntityTypeBuilder<Business> builder)
    {
        builder.ToTable("businesses", table =>
        {
            table.HasCheckConstraint(
                "ck_businesses_slug_format",
                "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");

            table.HasCheckConstraint(
                "ck_businesses_currency_format",
                "currency ~ '^[A-Z]{3}$'");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_businesses");

        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Slug)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.TimeZone)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.Currency)
            .HasColumnType("char(3)")
            .HasMaxLength(3)
            .IsFixedLength()
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasIndex(x => x.Slug)
            .IsUnique()
            .HasDatabaseName("uq_businesses_slug");
    }
}

