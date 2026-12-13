using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;

namespace OlgaxBook.API.Filters;

/// <summary>
/// Keys and helpers for reading the verified <see cref="ActiveBusinessMembership"/>
/// attached to <see cref="HttpContext.Items"/> by <see cref="RequireBusinessPermissionAttribute"/>.
/// </summary>
public static class BusinessAuthorizationHttpContextExtensions
{
    internal const string ActiveMembershipItemKey = "OlgaxBook.ActiveBusinessMembership";

    public static ActiveBusinessMembership? GetActiveBusinessMembership(this HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        return httpContext.Items.TryGetValue(ActiveMembershipItemKey, out var value)
            ? value as ActiveBusinessMembership
            : null;
    }
}

/// <summary>
/// Reusable endpoint policy filter enforcing live active business membership and the
/// required D2 permission against the route <c>{businessId}</c> parameter.
/// Pair with <c>[Authorize]</c> so OpenAPI documents the Bearer JWT requirement.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequireBusinessPermissionAttribute : TypeFilterAttribute
{
    public const string DefaultRouteParameterName = "businessId";

    public RequireBusinessPermissionAttribute(
        string permission,
        string routeParameterName = DefaultRouteParameterName)
        : base(typeof(BusinessPermissionActionFilter))
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        ArgumentException.ThrowIfNullOrWhiteSpace(routeParameterName);

        Arguments = [permission, routeParameterName];
    }

    private sealed class BusinessPermissionActionFilter : IAsyncActionFilter
    {
        private readonly IBusinessAuthorizationService _authorizationService;
        private readonly string _permission;
        private readonly string _routeParameterName;

        public BusinessPermissionActionFilter(
            IBusinessAuthorizationService authorizationService,
            string permission,
            string routeParameterName)
        {
            _authorizationService = authorizationService;
            _permission = permission;
            _routeParameterName = routeParameterName;
        }

        public async Task OnActionExecutionAsync(
            ActionExecutingContext context,
            ActionExecutionDelegate next)
        {
            if (!context.RouteData.Values.TryGetValue(_routeParameterName, out var rawBusinessId)
                || !Guid.TryParse(rawBusinessId?.ToString(), out var businessId)
                || businessId == Guid.Empty)
            {
                throw AppValidationException.ForField(
                    _routeParameterName,
                    $"A valid '{_routeParameterName}' route parameter is required.");
            }

            var membership = await _authorizationService.AuthorizeAsync(
                businessId,
                _permission,
                context.HttpContext.RequestAborted);

            context.HttpContext.Items[BusinessAuthorizationHttpContextExtensions.ActiveMembershipItemKey] =
                membership;

            await next();
        }
    }
}
