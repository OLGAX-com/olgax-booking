using System.Diagnostics;
using System.Globalization;
using System.Threading.RateLimiting;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;

using OlgaxBook.API.Configuration;

namespace OlgaxBook.API.Extensions;

public static class ApiSecurityExtensions
{
    private const string RateLimitExceededDetail =
        "Too many requests. Please try again later.";

    public static IServiceCollection AddApiCors(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var corsSettings = configuration
            .GetSection(CorsSettings.SectionName)
            .Get<CorsSettings>() ?? new CorsSettings();

        var allowedOrigins = corsSettings.GetValidatedOrigins();

        services.AddCors(options =>
        {
            options.AddPolicy(CorsSettings.PolicyName, policy =>
            {
                if (allowedOrigins.Length == 0)
                {
                    return;
                }

                policy
                    .WithOrigins(allowedOrigins)
                    .WithMethods(
                        HttpMethods.Get,
                        HttpMethods.Post,
                        HttpMethods.Put,
                        HttpMethods.Patch,
                        HttpMethods.Delete)
                    .WithHeaders(
                        HeaderNames.Authorization,
                        HeaderNames.ContentType,
                        HeaderNames.Accept,
                        "Idempotency-Key")
                    .WithExposedHeaders(
                        HeaderNames.Location,
                        HeaderNames.RetryAfter)
                    .AllowCredentials()
                    .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
            });
        });

        return services;
    }

    public static IServiceCollection AddApiRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var rateLimitingSettings = configuration
            .GetSection(RateLimitingSettings.SectionName)
            .Get<RateLimitingSettings>() ?? new RateLimitingSettings();

        rateLimitingSettings.Validate();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            if (rateLimitingSettings.Enabled)
            {
                var window = TimeSpan.FromSeconds(rateLimitingSettings.WindowSeconds);

                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: GetClientIpPartitionKey(httpContext),
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = rateLimitingSettings.PermitLimit,
                            Window = window,
                            QueueLimit = rateLimitingSettings.QueueLimit,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                            AutoReplenishment = true
                        }));
            }

            RegisterFixedWindowPolicy(
                options,
                RateLimitingSettings.AuthPolicyName,
                rateLimitingSettings.Auth,
                rateLimitingSettings.Enabled);

            RegisterFixedWindowPolicy(
                options,
                RateLimitingSettings.PublicPolicyName,
                rateLimitingSettings.Public,
                rateLimitingSettings.Enabled);

            options.OnRejected = async (rejectedContext, cancellationToken) =>
            {
                var httpContext = rejectedContext.HttpContext;
                var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

                httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

                if (rejectedContext.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    var retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
                    httpContext.Response.Headers.RetryAfter =
                        retryAfterSeconds.ToString(CultureInfo.InvariantCulture);
                }

                var logger = httpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("OlgaxBook.API.RateLimiting");

                logger.LogWarning(
                    "Rate limit exceeded for {Method} {Path}. TraceId: {TraceId}",
                    httpContext.Request.Method,
                    httpContext.Request.Path,
                    traceId);

                var problemDetails = new ProblemDetails
                {
                    Type = "https://httpstatuses.com/429",
                    Title = "Too Many Requests",
                    Status = StatusCodes.Status429TooManyRequests,
                    Detail = RateLimitExceededDetail,
                    Instance = httpContext.Request.Path
                };
                problemDetails.Extensions["traceId"] = traceId;

                var problemDetailsService = httpContext.RequestServices
                    .GetService<IProblemDetailsService>();

                var written = problemDetailsService is not null
                    && await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
                    {
                        HttpContext = httpContext,
                        ProblemDetails = problemDetails
                    });

                if (!written)
                {
                    await httpContext.Response.WriteAsJsonAsync(
                        problemDetails,
                        typeof(ProblemDetails),
                        options: null,
                        contentType: "application/problem+json",
                        cancellationToken);
                }
            };
        });

        return services;
    }

    private static void RegisterFixedWindowPolicy(
        RateLimiterOptions options,
        string policyName,
        RateLimitPolicySettings policySettings,
        bool enabled)
    {
        if (!enabled)
        {
            options.AddPolicy(
                policyName,
                _ => RateLimitPartition.GetNoLimiter("disabled"));
            return;
        }

        var window = TimeSpan.FromSeconds(policySettings.WindowSeconds);

        options.AddPolicy(policyName, httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: GetClientIpPartitionKey(httpContext),
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = policySettings.PermitLimit,
                    Window = window,
                    QueueLimit = policySettings.QueueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    AutoReplenishment = true
                }));
    }

    private static string GetClientIpPartitionKey(HttpContext httpContext)
    {
        var remoteIp = httpContext.Connection.RemoteIpAddress;
        if (remoteIp is null)
        {
            return "unknown";
        }

        if (remoteIp.IsIPv4MappedToIPv6)
        {
            remoteIp = remoteIp.MapToIPv4();
        }

        return remoteIp.ToString();
    }
}

