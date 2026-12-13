using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace OlgaxBook.IntegrationTests.Infrastructure;

/// <summary>
/// Reusable <see cref="WebApplicationFactory{TEntryPoint}"/> for booting OlgaxBook.API
/// in-memory with deterministic test JWT configuration, an optional database connection
/// string override for isolated test databases, and a test-only protected probe controller.
/// </summary>
public class ApiTestFactory : WebApplicationFactory<Program>
{
    public const string TestIssuer = "OlgaxBook.API.Tests";
    public const string TestAudience = "OlgaxBook.Web.Tests";
    public const string TestSigningKey = "OlgaxBook-IntegrationTests-SigningKey-Min32Bytes!";
    public const string AuthProbeRoute = "/_test/auth-probe";
    public const string TestConnectionStringEnvVar = "OLGAXBOOK_TEST_CONNECTION_STRING";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        // UseSetting populates host configuration BEFORE Program.cs executes
        // builder.Services.AddApiAuthentication(builder.Configuration).
        builder.UseSetting("Jwt:Issuer", TestIssuer);
        builder.UseSetting("Jwt:Audience", TestAudience);
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("Jwt:AccessTokenMinutes", "15");
        builder.UseSetting("Jwt:RefreshTokenDays", "7");

        var testConnectionString = Environment.GetEnvironmentVariable(TestConnectionStringEnvVar);
        if (!string.IsNullOrWhiteSpace(testConnectionString))
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", testConnectionString);
        }

        builder.ConfigureServices(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(AuthProbeController).Assembly);
        });
    }
}
