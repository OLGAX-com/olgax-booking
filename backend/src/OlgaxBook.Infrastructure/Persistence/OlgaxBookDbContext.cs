
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Infrastructure.Persistence.Identity;
using OlgaxBook.Infrastructure.Persistence.Configurations;

namespace OlgaxBook.Infrastructure.Persistence;

public class OlgaxBookDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public OlgaxBookDbContext(
        DbContextOptions<OlgaxBookDbContext> options)
        : base(options)
    {
    }

    // Platform
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<BusinessMembership> BusinessMemberships => Set<BusinessMembership>();
    public DbSet<BusinessInvitation> BusinessInvitations => Set<BusinessInvitation>();

    // Booking
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<AppointmentService> AppointmentServices => Set<AppointmentService>();

    // Resource Management
    public DbSet<Service> Services => Set<Service>();
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    public DbSet<StaffService> StaffServices => Set<StaffService>();
    public DbSet<StaffSchedule> StaffSchedules => Set<StaffSchedule>();
    public DbSet<StaffAvailabilityException> StaffAvailabilityExceptions
        => Set<StaffAvailabilityException>();
    public DbSet<BusinessCustomer> BusinessCustomers => Set<BusinessCustomer>();

    // Integrations
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<PaymentCheckoutSession> PaymentCheckoutSessions => Set<PaymentCheckoutSession>();
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();

    // Business Management
    public DbSet<BusinessOperatingHours> BusinessOperatingHours
        => Set<BusinessOperatingHours>();
    public DbSet<BusinessHoliday> BusinessHolidays => Set<BusinessHoliday>();
    public DbSet<BusinessSetting> BusinessSettings => Set<BusinessSetting>();
    public DbSet<BusinessAuditLog> BusinessAuditLogs => Set<BusinessAuditLog>();

    public override int SaveChanges()
        => SaveChanges(acceptAllChangesOnSuccess: true);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyUtcAuditTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default)
        => SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ApplyUtcAuditTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyUtcAuditTimestamps()
    {
        var utcNow = DateTimeOffset.UtcNow;

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            switch (entry.Entity)
            {
                case AuditableEntity:
                    ApplyCreatedTimestamp(entry, nameof(AuditableEntity.CreatedAt), utcNow);
                    ApplyUpdatedTimestamp(entry, nameof(AuditableEntity.UpdatedAt), utcNow);
                    break;

                case ApplicationUser:
                    ApplyCreatedTimestamp(entry, nameof(ApplicationUser.CreatedAt), utcNow);
                    ApplyUpdatedTimestamp(entry, nameof(ApplicationUser.UpdatedAt), utcNow);
                    break;

                case BusinessSetting:
                    ApplyUpdatedTimestamp(entry, nameof(BusinessSetting.UpdatedAt), utcNow);
                    break;

                case RefreshToken:
                    ApplyCreatedTimestamp(entry, nameof(RefreshToken.CreatedAt), utcNow);
                    break;

                case Notification:
                    ApplyCreatedTimestamp(entry, nameof(Notification.CreatedAt), utcNow);
                    break;

                case WebhookEvent:
                    ApplyCreatedTimestamp(entry, nameof(WebhookEvent.ReceivedAt), utcNow);
                    break;

                case StaffService:
                    ApplyCreatedTimestamp(entry, nameof(StaffService.CreatedAt), utcNow);
                    break;
            }
        }
    }

    private static void ApplyCreatedTimestamp(
        EntityEntry entry,
        string createdAtPropertyName,
        DateTimeOffset utcNow)
    {
        var createdAtProperty = entry.Property(createdAtPropertyName);

        if (entry.State == EntityState.Added)
        {
            var currentValue = createdAtProperty.CurrentValue is DateTimeOffset value
                ? value
                : default;

            createdAtProperty.CurrentValue = currentValue == default
                ? utcNow
                : currentValue.ToUniversalTime();
        }
        else if (entry.State == EntityState.Modified)
        {
            createdAtProperty.CurrentValue = createdAtProperty.OriginalValue;
            createdAtProperty.IsModified = false;
        }
    }

    private static void ApplyUpdatedTimestamp(
        EntityEntry entry,
        string updatedAtPropertyName,
        DateTimeOffset utcNow)
    {
        var updatedAtProperty = entry.Property(updatedAtPropertyName);
        updatedAtProperty.CurrentValue = utcNow;

        if (entry.State == EntityState.Modified)
        {
            updatedAtProperty.IsModified = true;
        }
    }

    
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    base.OnModelCreating(modelBuilder);

    // 1. Application Users
    modelBuilder.Entity<ApplicationUser>(entity =>
    {
        entity.ToTable("asp_net_users", table =>
            table.HasCheckConstraint(
                "ck_asp_net_users_access_failed_count",
                "access_failed_count >= 0"));

        entity.HasKey(user => user.Id)
            .HasName("pk_asp_net_users");

        entity.Property(user => user.FullName)
            .HasMaxLength(200)
            .IsRequired();

        entity.Property(user => user.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        entity.Property(user => user.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        entity.Property(user => user.UpdatedAt)
            .IsRequired()
            .HasDefaultValueSql("now()");

        entity.HasIndex(user => user.NormalizedUserName)
            .HasDatabaseName("uq_asp_net_users_normalized_user_name")
            .IsUnique()
            .HasFilter("normalized_user_name IS NOT NULL");

        entity.HasIndex(user => user.NormalizedEmail)
            .HasDatabaseName("uq_asp_net_users_normalized_email")
            .IsUnique()
            .HasFilter("normalized_email IS NOT NULL");
    });

    // 2. Identity Roles
    modelBuilder.Entity<IdentityRole<Guid>>(entity =>
    {
        entity.ToTable("asp_net_roles");

        entity.HasKey(role => role.Id)
            .HasName("pk_asp_net_roles");

        entity.HasIndex(role => role.NormalizedName)
            .HasDatabaseName("uq_asp_net_roles_normalized_name")
            .IsUnique()
            .HasFilter("normalized_name IS NOT NULL");
    });

    // 3. Identity User Roles
    modelBuilder.Entity<IdentityUserRole<Guid>>(entity =>
    {
        entity.ToTable("asp_net_user_roles");

        entity.HasKey(role => new { role.UserId, role.RoleId })
            .HasName("pk_asp_net_user_roles");

        entity.HasIndex(role => role.RoleId)
            .HasDatabaseName("ix_asp_net_user_roles_role_id");

        entity.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(role => role.UserId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_asp_net_user_roles_user_id");

        entity.HasOne<IdentityRole<Guid>>()
            .WithMany()
            .HasForeignKey(role => role.RoleId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_asp_net_user_roles_role_id");
    });

    // 4. Identity User Claims
    modelBuilder.Entity<IdentityUserClaim<Guid>>(entity =>
    {
        entity.ToTable("asp_net_user_claims");

        entity.HasKey(claim => claim.Id)
            .HasName("pk_asp_net_user_claims");

        entity.HasIndex(claim => claim.UserId)
            .HasDatabaseName("ix_asp_net_user_claims_user_id");

        entity.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(claim => claim.UserId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_asp_net_user_claims_user_id");
    });

    // 5. Identity User Logins
    modelBuilder.Entity<IdentityUserLogin<Guid>>(entity =>
    {
        entity.ToTable("asp_net_user_logins");

        entity.HasKey(login => new
            {
                login.LoginProvider,
                login.ProviderKey
            })
            .HasName("pk_asp_net_user_logins");

        entity.HasIndex(login => login.UserId)
            .HasDatabaseName("ix_asp_net_user_logins_user_id");

        entity.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(login => login.UserId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_asp_net_user_logins_user_id");
    });

    // 6. Identity User Tokens
    modelBuilder.Entity<IdentityUserToken<Guid>>(entity =>
    {
        entity.ToTable("asp_net_user_tokens");

        entity.HasKey(token => new
            {
                token.UserId,
                token.LoginProvider,
                token.Name
            })
            .HasName("pk_asp_net_user_tokens");

        entity.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(token => token.UserId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_asp_net_user_tokens_user_id");
    });

    // 7. Identity Role Claims
    modelBuilder.Entity<IdentityRoleClaim<Guid>>(entity =>
    {
        entity.ToTable("asp_net_role_claims");

        entity.HasKey(claim => claim.Id)
            .HasName("pk_asp_net_role_claims");

        entity.HasIndex(claim => claim.RoleId)
            .HasDatabaseName("ix_asp_net_role_claims_role_id");

        entity.HasOne<IdentityRole<Guid>>()
            .WithMany()
            .HasForeignKey(claim => claim.RoleId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_asp_net_role_claims_role_id");
    });

    // Domain enum conversions and database CHECK constraints
    EnumConfigurations.ConfigureEnums(modelBuilder);

    // Custom domain entity configurations
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(OlgaxBookDbContext).Assembly);
    
}

}
