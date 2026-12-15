using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.BusinessManagement.Analytics.Abstractions;
using OlgaxBook.Application.BusinessManagement.Analytics.Services;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Services;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;
using OlgaxBook.Infrastructure.BusinessManagement.Repositories;
using OlgaxBook.Infrastructure.BusinessManagement.Services;
using OlgaxBook.Infrastructure.Modules.Platform.Businesses;
using OlgaxBook.Infrastructure.Modules.Platform.Identity;
using OlgaxBook.Infrastructure.Modules.ResourceManagement.Customers;
using OlgaxBook.Infrastructure.Persistence;
using OlgaxBook.Infrastructure.Persistence.Authorization;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        // Database
        services.AddDbContext<OlgaxBookDbContext>(options =>
            options
                .UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention());

        // ASP.NET Core Identity
        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.Stores.SchemaVersion =
                    IdentitySchemaVersions.Version2;
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<OlgaxBookDbContext>();

        // Live business membership reader for per-request authorization (D2)
        services.AddScoped<IBusinessMembershipReader, BusinessMembershipReader>();

        // Platform authentication & user registration (M1-F01 / M1-F02)
        services.AddScoped<IUserRegistrationStore, IdentityUserRegistrationStore>();
        services.AddScoped<IRegisterUserHandler, RegisterUserHandler>();
        services.AddScoped<IAuthSessionStore, IdentityAuthSessionStore>();
        services.AddScoped<ILoginHandler, LoginHandler>();
        services.AddScoped<IRefreshSessionHandler, RefreshSessionHandler>();
        services.AddScoped<ILogoutHandler, LogoutHandler>();
        services.AddScoped<IGetCurrentUserHandler, GetCurrentUserHandler>();

        // Platform business workspaces (M1-F04 / M1-F05)
        services.AddScoped<IBusinessCreationStore, BusinessCreationStore>();
        services.AddScoped<ICreateBusinessHandler, CreateBusinessHandler>();
        services.AddScoped<IAccessibleBusinessesReader, AccessibleBusinessesReader>();
        services.AddScoped<IGetAccessibleBusinessesHandler, GetAccessibleBusinessesHandler>();

        // Module 3 — Resource Management: Customers & Booking Lookup (M3-F07 / Task 52)
        services.AddScoped<IBusinessCustomerStore, BusinessCustomerStore>();
        services.AddScoped<IBusinessCustomerService, BusinessCustomerService>();

        // Module 5 — Business Operational Settings (M5-F04 / Task 65)
        services.AddScoped<IBusinessSettingRepository, BusinessSettingRepository>();
        services.AddScoped<IBusinessSettingsAuditPublisher, BusinessSettingsAuditPublisher>();
        services.AddSingleton<BusinessSettingsValidator>();
        services.AddScoped<BusinessSettingsService>();
        services.AddScoped<IBusinessSettingsService>(
            sp => sp.GetRequiredService<BusinessSettingsService>());
        services.AddScoped<IBusinessSettingsReader>(
            sp => sp.GetRequiredService<BusinessSettingsService>());

        // Module 5 — Business Analytics & Operational Reports (M5-F02 / M5-F03 / M5-F07 / M5-F08)
        services.AddScoped<IBusinessAnalyticsRepository, BusinessAnalyticsRepository>();
        services.AddScoped<IBusinessAnalyticsService, BusinessAnalyticsService>();

        return services;
    }
}
