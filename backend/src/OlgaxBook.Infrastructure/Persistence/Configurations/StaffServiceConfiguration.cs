using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class StaffServiceConfiguration : IEntityTypeConfiguration<StaffService>
{
    public void Configure(EntityTypeBuilder<StaffService> builder)
    {
        builder.ToTable("staff_services");

        builder.HasKey(x => new { x.BusinessId, x.StaffMemberId, x.ServiceId })
            .HasName("pk_staff_services");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.StaffMemberId)
            .IsRequired();

        builder.Property(x => x.ServiceId)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany()
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_staff_services_business_id");

        builder.HasOne(x => x.StaffMember)
            .WithMany(s => s.StaffServices)
            .HasPrincipalKey(s => new { s.BusinessId, s.Id })
            .HasForeignKey(x => new { x.BusinessId, x.StaffMemberId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_staff_services_staff_member");

        builder.HasOne(x => x.Service)
            .WithMany(s => s.StaffServices)
            .HasPrincipalKey(s => new { s.BusinessId, s.Id })
            .HasForeignKey(x => new { x.BusinessId, x.ServiceId })
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_staff_services_service");

        builder.HasIndex(x => new { x.BusinessId, x.ServiceId })
            .HasDatabaseName("ix_staff_services_business_id_service_id");
    }
}

