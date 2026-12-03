using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class StaffMemberConfiguration : IEntityTypeConfiguration<StaffMember>
{
    public void Configure(EntityTypeBuilder<StaffMember> builder)
    {
        builder.ToTable("staff_members");

        builder.HasKey(x => x.Id)
            .HasName("pk_staff_members");

        builder.HasAlternateKey(x => new { x.BusinessId, x.Id })
            .HasName("uq_staff_members_business_id_id");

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

        builder.Property(x => x.Phone)
            .HasMaxLength(50)
            .IsRequired(false);

        builder.Property(x => x.JobTitle)
            .HasMaxLength(150)
            .IsRequired(false);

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
            .WithMany(b => b.StaffMembers)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_staff_members_business_id");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_staff_members_user_id");

        builder.HasIndex(x => new { x.BusinessId, x.UserId })
            .IsUnique()
            .HasFilter("user_id IS NOT NULL")
            .HasDatabaseName("uq_staff_members_business_id_user_id");

        builder.HasIndex(x => new { x.BusinessId, x.IsActive })
            .HasDatabaseName("ix_staff_members_business_id_is_active");

        builder.HasIndex(x => x.UserId)
            .HasFilter("user_id IS NOT NULL")
            .HasDatabaseName("ix_staff_members_user_id");
    }
}

