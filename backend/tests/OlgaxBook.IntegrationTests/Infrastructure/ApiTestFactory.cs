using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace OlgaxBook.IntegrationTests.Infrastructure;

/// <summary>
/// Reusable <see cref="WebApplicationFactory{TEntryPoint}"/> for booting OlgaxBook.API
/// in the isolated "Testing" environment against the PostgreSQL 17 test database,
/// with deterministic test JWT settings and a test-only protected probe controller.
/// </summary>
public class ApiTestFactory : WebApplicationFactory<Program>
{
    public const string TestIssuer = "OlgaxBook.API.Tests";
    public const string TestAudience = "OlgaxBook.Web.Tests";
    public const string TestSigningKey = "OlgaxBook-IntegrationTests-SigningKey-Min32Bytes!";
    public const string AuthProbeRoute = "/_test/auth-probe";
    public const string TestConnectionStringEnvVar = "OLGAXBOOK_TEST_CONNECTION_STRING";

    private readonly string _connectionString;

    public ApiTestFactory(string? connectionString = null)
    {
        _connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? ResolveTestConnectionString()
            : connectionString;
    }

    public static string ResolveTestConnectionString()
    {
        var envConnection = Environment.GetEnvironmentVariable(TestConnectionStringEnvVar);
        if (!string.IsNullOrWhiteSpace(envConnection))
        {
            return envConnection;
        }

        var testConfig = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.Testing.json", optional: false)
            .Build();

        var connectionString = testConfig.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Test connection string is missing. Set '{TestConnectionStringEnvVar}' or configure ConnectionStrings:DefaultConnection in appsettings.Testing.json.");
        }

        return connectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" ensures local Development user-secrets (and the dev DB) are never loaded.
        builder.UseEnvironment("Testing");

        // UseSetting populates host configuration BEFORE Program.cs executes
        // builder.Services.AddApiAuthentication(...) and reads DefaultConnection.
        builder.UseSetting("Jwt:Issuer", TestIssuer);
        builder.UseSetting("Jwt:Audience", TestAudience);
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("Jwt:AccessTokenMinutes", "15");
        builder.UseSetting("Jwt:RefreshTokenDays", "7");
        builder.UseSetting("RateLimiting:PermitLimit", "10000");
        builder.UseSetting("RateLimiting:Auth:PermitLimit", "1000");
        builder.UseSetting("RateLimiting:Public:PermitLimit", "1000");
        builder.UseSetting("Reminders:Enabled", "false");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);

        builder.ConfigureServices(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(AuthProbeController).Assembly);
        });
    }
}
