using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class BusinessMembershipConfiguration : IEntityTypeConfiguration<BusinessMembership>
{
    public void Configure(EntityTypeBuilder<BusinessMembership> builder)
    {
        builder.ToTable("business_memberships");

        builder.HasKey(x => x.Id)
            .HasName("pk_business_memberships");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.UserId)
            .IsRequired();

        builder.Property(x => x.JoinedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.RevokedAt)
            .IsRequired(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany(b => b.Memberships)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_memberships_business_id");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_memberships_user_id");

        builder.HasIndex(x => new { x.BusinessId, x.UserId })
            .IsUnique()
            .HasDatabaseName("uq_business_memberships_business_id_user_id");

        builder.HasIndex(x => new { x.UserId, x.Status })
            .HasDatabaseName("ix_business_memberships_user_id_status");

        builder.HasIndex(x => new { x.BusinessId, x.Role, x.Status })
            .HasDatabaseName("ix_business_memberships_business_id_role_status");
    }
}

