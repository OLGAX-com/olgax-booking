
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Identity;

using OlgaxBook.API.Configuration;
using OlgaxBook.API.Extensions;
using OlgaxBook.API.Middleware;
using OlgaxBook.API.Services;
using OlgaxBook.Infrastructure.Extensions;
using OlgaxBook.Infrastructure.Modules.Integrations.Checkout;
using OlgaxBook.Infrastructure.Persistence.Identity;

var builder = WebApplication.CreateBuilder(args);

// Register API controllers and shared JSON conventions
builder.Services
    .AddControllers()
    .AddJsonOptions(options => ConfigureJsonOptions(options.JsonSerializerOptions));

builder.Services.ConfigureHttpJsonOptions(options =>
    ConfigureJsonOptions(options.SerializerOptions));

// Global RFC 9457 ProblemDetails and exception handling
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;

        var statusCode = context.ProblemDetails.Status
            ?? context.HttpContext.Response.StatusCode;

        if (statusCode >= StatusCodes.Status400BadRequest
            && (string.IsNullOrWhiteSpace(context.ProblemDetails.Type)
                || string.Equals(context.ProblemDetails.Type, "about:blank", StringComparison.OrdinalIgnoreCase)
                || context.ProblemDetails.Type.StartsWith("https://tools.ietf.org/", StringComparison.OrdinalIgnoreCase)))
        {
            context.ProblemDetails.Type = $"https://httpstatuses.com/{statusCode}";
        }

        context.ProblemDetails.Extensions["traceId"] =
            Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
    };
});

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Register API CORS, rate limiting, and JWT authentication
builder.Services.AddApiCors(builder.Configuration);
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddApiAuthentication(builder.Configuration);

// Register infrastructure services
var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Database connection string 'DefaultConnection' is missing.");

builder.Services.AddInfrastructure(connectionString);

// Register ASP.NET Core Identity token providers for email verification (M1-P01)
builder.Services.AddDataProtection();
builder.Services
    .AddIdentityCore<ApplicationUser>()
    .AddDefaultTokenProviders();
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
    options.TokenLifespan = TimeSpan.FromHours(24));

// Scheduled appointment reminder background worker (M4-F02 / T-M4F02-1)
builder.Services.Configure<ReminderSettings>(
    builder.Configuration.GetSection(ReminderSettings.SectionName));
builder.Services.AddHostedService<ReminderBackgroundService>();

// Online payment gateway checkout & webhook verification settings (T-M4P01-1)
builder.Services.Configure<PaymentGatewaySettings>(
    builder.Configuration.GetSection(PaymentGatewaySettings.SectionName));

// OpenAPI
builder.Services.AddApiOpenApi();

var app = builder.Build();

// HTTP request pipeline
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseCors(CorsSettings.PolicyName);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.Run();

static void ConfigureJsonOptions(JsonSerializerOptions serializerOptions)
{
    serializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    serializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
    serializerOptions.Converters.Add(
        new JsonStringEnumConverter(
            namingPolicy: JsonNamingPolicy.CamelCase,
            allowIntegerValues: false));
}

public partial class Program;
