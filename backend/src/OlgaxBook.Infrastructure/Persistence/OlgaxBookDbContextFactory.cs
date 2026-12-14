using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Infrastructure.Extensions;

namespace OlgaxBook.Infrastructure.Persistence;

public sealed class OlgaxBookDbContextFactory : IDesignTimeDbContextFactory<OlgaxBookDbContext>
{
    private const string OfflineDesignTimePlaceholderConnectionString =
        "Host=localhost;Port=5432;Database=olgax_book_designtime;Username=postgres";

    public OlgaxBookDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? Environment.GetEnvironmentVariable("OLGAX_DESIGNTIME_CONNECTION")
            ?? OfflineDesignTimePlaceholderConnectionString;

        var services = new ServiceCollection();
        services.AddInfrastructure(connectionString);

        // Intentionally not wrapped in a using block: returning OlgaxBookDbContext
        // requires the backing DI service provider to remain alive for EF tooling.
        var serviceProvider = services.BuildServiceProvider();

        return serviceProvider.GetRequiredService<OlgaxBookDbContext>();
    }
}

