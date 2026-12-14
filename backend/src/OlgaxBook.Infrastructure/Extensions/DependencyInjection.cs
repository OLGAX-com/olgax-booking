
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Services;
using OlgaxBook.Infrastructure.BusinessManagement.Repositories;
using OlgaxBook.Infrastructure.BusinessManagement.Services;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContext<OlgaxBookDbContext>(options =>
            options.UseNpgsql(connectionString));

        // Module 5 — Business Operational Settings (M5-F04 / Task 65)
        services.AddScoped<IBusinessSettingRepository, BusinessSettingRepository>();
        services.AddSingleton<BusinessSettingsValidator>();
        services.AddScoped<BusinessSettingsService>();
        services.AddScoped<IBusinessSettingsService>(
            sp => sp.GetRequiredService<BusinessSettingsService>());
        services.AddScoped<IBusinessSettingsReader>(
            sp => sp.GetRequiredService<BusinessSettingsService>());

        // TEMPORARY adapters until M1 (Business/Membership) and SF-02/SF-03/SF-06 are merged.
        services.AddScoped<IBusinessSettingsAccessService, TemporaryBusinessSettingsAccessService>();
        services.AddScoped<IBusinessSettingsAuditPublisher, TemporaryBusinessSettingsAuditPublisher>();

        return services;
    }
}
