using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class BusinessCustomerConfiguration : IEntityTypeConfiguration<BusinessCustomer>
{
    public void Configure(EntityTypeBuilder<BusinessCustomer> builder)
    {
        builder.ToTable("business_customers", table =>
        {
            table.HasCheckConstraint(
                "ck_business_customers_email_consistency",
                "(email IS NULL AND normalized_email IS NULL) OR (email IS NOT NULL AND normalized_email IS NOT NULL AND btrim(email) <> '' AND normalized_email = btrim(normalized_email) AND normalized_email <> '')");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_business_customers");

        builder.HasAlternateKey(x => new { x.BusinessId, x.Id })
            .HasName("uq_business_customers_business_id_id");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.UserId)
            .IsRequired(false);

        builder.Property(x => x.FullName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Email)
            .HasMaxLength(256)
            .IsRequired(false);

        builder.Property(x => x.NormalizedEmail)
            .HasMaxLength(256)
            .IsRequired(false);

        builder.Property(x => x.Phone)
            .HasMaxLength(50)
            .IsRequired(false);

        builder.Property(x => x.Notes)
            .IsRequired(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany(b => b.BusinessCustomers)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_customers_business_id");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_customers_user_id");

        builder.HasIndex(x => new { x.BusinessId, x.NormalizedEmail })
            .IsUnique()
            .HasFilter("normalized_email IS NOT NULL")
            .HasDatabaseName("uq_business_customers_business_id_normalized_email");

        builder.HasIndex(x => new { x.BusinessId, x.UserId })
            .IsUnique()
            .HasFilter("user_id IS NOT NULL")
            .HasDatabaseName("uq_business_customers_business_id_user_id");

        builder.HasIndex(x => new { x.BusinessId, x.FullName })
            .HasDatabaseName("ix_business_customers_business_id_full_name");
    }
}

