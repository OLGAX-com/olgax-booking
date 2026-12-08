using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;

namespace OlgaxBook.API.Extensions;

public static class OpenApiExtensions
{
    private const string DocumentName = "v1";
    private const string BearerSchemeName = "Bearer";

    public static IServiceCollection AddApiOpenApi(this IServiceCollection services)
    {
        services.AddOpenApi(DocumentName, options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Olgax Book API";
                document.Info.Version = DocumentName;
                document.Info.Description =
                    "Olgax Book self-hostable multi-business booking management API.";

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??=
                    new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[BearerSchemeName] =
                    new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.Http,
                        Scheme = "bearer",
                        BearerFormat = "JWT",
                        Description = "JWT Bearer access token authentication."
                    };

                return Task.CompletedTask;
            });

            options.AddOperationTransformer((operation, context, _) =>
            {
                var metadata = context.Description.ActionDescriptor.EndpointMetadata;
                var hasAuthorize = metadata.OfType<IAuthorizeData>().Any();
                var hasAllowAnonymous = metadata.OfType<IAllowAnonymous>().Any();

                if (hasAuthorize && !hasAllowAnonymous)
                {
                    operation.Security ??= [];
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(BearerSchemeName, context.Document)] = []
                    });
                }

                return Task.CompletedTask;
            });
        });

        return services;
    }
}
