using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OlgaxBook.Domain.BusinessManagement;

namespace OlgaxBook.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for <see cref="BusinessSetting"/> (<c>M5-F04</c>).
/// Physical identifier casing (<c>Q1</c>) and migration generation remain deferred
/// until the team approves the physical database schema (<c>database-design-decisions.md</c> §10).
/// </summary>
public sealed class BusinessSettingConfiguration : IEntityTypeConfiguration<BusinessSetting>
{
    public void Configure(EntityTypeBuilder<BusinessSetting> builder)
    {
        builder.HasKey(setting => setting.Id);

        builder.Property(setting => setting.Id)
            .ValueGeneratedNever();

        builder.Property(setting => setting.BusinessId)
            .IsRequired();

        builder.Property(setting => setting.SettingKey)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(setting => setting.SettingValue)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(setting => setting.UpdatedAt)
            .IsRequired();

        builder.HasIndex(setting => new { setting.BusinessId, setting.SettingKey })
            .IsUnique();
    }
}
