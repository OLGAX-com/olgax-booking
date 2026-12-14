using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using OlgaxBook.Domain.Modules.BusinessManagement.Entities;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

public sealed class BusinessSettingConfiguration : IEntityTypeConfiguration<BusinessSetting>
{
    public void Configure(EntityTypeBuilder<BusinessSetting> builder)
    {
        builder.ToTable("business_settings", table =>
        {
            table.HasCheckConstraint(
                "ck_business_settings_key_non_empty",
                "btrim(setting_key) <> ''");
        });

        builder.HasKey(x => x.Id)
            .HasName("pk_business_settings");

        builder.Property(x => x.BusinessId)
            .IsRequired();

        builder.Property(x => x.SettingKey)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.SettingValue)
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        builder.HasOne(x => x.Business)
            .WithMany(b => b.Settings)
            .HasForeignKey(x => x.BusinessId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_business_settings_business_id");

        builder.HasIndex(x => new { x.BusinessId, x.SettingKey })
            .IsUnique()
            .HasDatabaseName("uq_business_settings_business_id_setting_key");
    }
}

