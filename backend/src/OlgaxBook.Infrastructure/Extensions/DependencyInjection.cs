
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

        return services;
    }
}
