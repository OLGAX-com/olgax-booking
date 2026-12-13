
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.Common.Interfaces;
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
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<OlgaxBookDbContext>();

        // Live business membership reader for per-request authorization (D2)
        services.AddScoped<IBusinessMembershipReader, BusinessMembershipReader>();

        return services;
    }
}
