using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class BusinessInvitationConfiguration : IEntityTypeConfiguration<BusinessInvitation>
{
    public void Configure(EntityTypeBuilder<BusinessInvitation> builder)
    {
        builder.ToTable("business_invitations", table =>
        {
            table.HasCheckConstraint(
                "ck_business_invitations_expires_after_created",
                "expires_at > created_at");

            table.HasCheckConstraint(
                "ck_business_invitations_email_consistency",
                "btrim(email) <> '' AND normalized_email = btrim(normalized_email) AND normalized_email <> ''");

            table.HasCheckConstraint(
                "ck_business_invitations_accepted_at",
                "(status = 'accepted' AND accepted_at IS NOT NULL) OR (status <> 'accepted' AND accepted_at IS NULL)");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_business_invitations");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.Email)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.NormalizedEmail)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(x => x.StaffMemberId)
            .IsRequired(false);

        builder.Property(x => x.InvitedByUserId)
            .IsRequired();

        builder.Property(x => x.TokenHash)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(x => x.ExpiresAt)
            .IsRequired();

        builder.Property(x => x.AcceptedAt)
            .IsRequired(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.Property(x => x.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany(b => b.Invitations)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_invitations_business_id");

        builder.HasOne(x => x.StaffMember)
            .WithMany()
            .HasPrincipalKey(s => new { s.BusinessId, s.Id })
            .HasForeignKey(x => new { x.BusinessId, x.StaffMemberId })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_invitations_staff_member");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.InvitedByUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_invitations_invited_by_user_id");

        builder.HasIndex(x => x.TokenHash)
            .IsUnique()
            .HasDatabaseName("uq_business_invitations_token_hash");

        builder.HasIndex(x => new { x.BusinessId, x.NormalizedEmail })
            .IsUnique()
            .HasFilter("status = 'pending'")
            .HasDatabaseName("uq_business_invitations_pending_email");

        builder.HasIndex(x => new { x.BusinessId, x.Status })
            .HasDatabaseName("ix_business_invitations_business_id_status");

        builder.HasIndex(x => new { x.BusinessId, x.StaffMemberId })
            .HasFilter("staff_member_id IS NOT NULL")
            .HasDatabaseName("ix_business_invitations_staff_member");
    }
}

