using System.Diagnostics;

using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.API.Middleware;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private const string UnexpectedErrorDetail =
        "An unexpected error occurred while processing your request.";

    private const string ValidationDetailFallback =
        "Please correct the highlighted fields and try again.";

    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ICorsPolicyProvider _corsPolicyProvider;
    private readonly ICorsService _corsService;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        ICorsPolicyProvider corsPolicyProvider,
        ICorsService corsService,
        ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _corsPolicyProvider = corsPolicyProvider;
        _corsService = corsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        var (statusCode, problemDetails) = CreateProblemDetails(httpContext, exception, traceId);

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(
                exception,
                "Unhandled exception while processing {Method} {Path}. TraceId: {TraceId}",
                httpContext.Request.Method,
                httpContext.Request.Path,
                traceId);
        }
        else
        {
            var errorCode = (exception as AppException)?.ErrorCode ?? "none";

            _logger.LogWarning(
                "Handled application exception {ExceptionType} with status {StatusCode} (Code: {ErrorCode}) for {Method} {Path}. TraceId: {TraceId}",
                exception.GetType().Name,
                statusCode,
                errorCode,
                httpContext.Request.Method,
                httpContext.Request.Path,
                traceId);
        }

        httpContext.Response.StatusCode = statusCode;
        await ApplyCorsHeadersAsync(httpContext);

        var written = await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problemDetails
        });

        if (!written)
        {
            await httpContext.Response.WriteAsJsonAsync(
                problemDetails,
                problemDetails.GetType(),
                options: null,
                contentType: "application/problem+json",
                cancellationToken);
        }

        return true;
    }

    private static (int StatusCode, ProblemDetails ProblemDetails) CreateProblemDetails(
        HttpContext httpContext,
        Exception exception,
        string traceId)
    {
        int statusCode;
        ProblemDetails problemDetails;

        switch (exception)
        {
            case AppValidationException validationException:
                statusCode = StatusCodes.Status400BadRequest;
                var errors = validationException.Errors.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value,
                    StringComparer.Ordinal);
                var detail = validationException.Errors.Count > 0
                    && string.Equals(
                        validationException.Message,
                        AppValidationException.DefaultMessage,
                        StringComparison.Ordinal)
                    ? ValidationDetailFallback
                    : validationException.Message;

                problemDetails = new ValidationProblemDetails(errors)
                {
                    Type = "https://httpstatuses.com/400",
                    Title = AppValidationException.DefaultMessage,
                    Status = statusCode,
                    Detail = detail,
                    Instance = httpContext.Request.Path
                };
                break;

            case UnauthorizedAppException unauthorizedException:
                statusCode = StatusCodes.Status401Unauthorized;
                problemDetails = new ProblemDetails
                {
                    Type = "https://httpstatuses.com/401",
                    Title = "Unauthorized",
                    Status = statusCode,
                    Detail = unauthorizedException.Message,
                    Instance = httpContext.Request.Path
                };
                break;

            case ForbiddenException forbiddenException:
                statusCode = StatusCodes.Status403Forbidden;
                problemDetails = new ProblemDetails
                {
                    Type = "https://httpstatuses.com/403",
                    Title = "Forbidden",
                    Status = statusCode,
                    Detail = forbiddenException.Message,
                    Instance = httpContext.Request.Path
                };
                break;

            case NotFoundException notFoundException:
                statusCode = StatusCodes.Status404NotFound;
                problemDetails = new ProblemDetails
                {
                    Type = "https://httpstatuses.com/404",
                    Title = "Not Found",
                    Status = statusCode,
                    Detail = notFoundException.Message,
                    Instance = httpContext.Request.Path
                };
                break;

            case ConflictException conflictException:
                statusCode = StatusCodes.Status409Conflict;
                problemDetails = new ProblemDetails
                {
                    Type = "https://httpstatuses.com/409",
                    Title = "Conflict",
                    Status = statusCode,
                    Detail = conflictException.Message,
                    Instance = httpContext.Request.Path
                };
                break;

            default:
                statusCode = StatusCodes.Status500InternalServerError;
                problemDetails = new ProblemDetails
                {
                    Type = "https://httpstatuses.com/500",
                    Title = "Internal Server Error",
                    Status = statusCode,
                    Detail = UnexpectedErrorDetail,
                    Instance = httpContext.Request.Path
                };
                break;
        }

        problemDetails.Extensions["traceId"] = traceId;

        if (statusCode < StatusCodes.Status500InternalServerError
            && exception is AppException mappedAppException
            && !string.IsNullOrWhiteSpace(mappedAppException.ErrorCode))
        {
            problemDetails.Extensions["code"] = mappedAppException.ErrorCode;
        }

        return (statusCode, problemDetails);
    }

    private async Task ApplyCorsHeadersAsync(HttpContext httpContext)
    {
        if (!httpContext.Request.Headers.ContainsKey(CorsConstants.Origin)
            || httpContext.Response.Headers.ContainsKey(CorsConstants.AccessControlAllowOrigin))
        {
            return;
        }

        var corsPolicy = await _corsPolicyProvider.GetPolicyAsync(
            httpContext,
            CorsSettings.PolicyName);

        if (corsPolicy is null)
        {
            return;
        }

        var corsResult = _corsService.EvaluatePolicy(httpContext, corsPolicy);
        _corsService.ApplyResult(corsResult, httpContext.Response);
    }
}

