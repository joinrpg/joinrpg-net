using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace JoinRpg.Portal.Infrastructure.XApi;

internal static class Swagger
{
    private const string ApiDescription = """
    Публичный API сайта [JoinRPG](https://joinrpg.ru).

    **Авторизация**
    1. `POST /x-api/token` с полями формы `username` (ваш email на joinrpg.ru), `password` и `grant_type=password`.
    2. Возьмите `access_token` из ответа.
    3. Передавайте его в заголовке `Authorization: Bearer <access_token>` или вставьте в **Authorize** выше.

    ---

    Public API of [JoinRPG](https://joinrpg.ru).

    **Authorization**
    1. `POST /x-api/token` with form fields `username` (your joinrpg.ru email), `password` and `grant_type=password`.
    2. Take `access_token` from the response.
    3. Send it as `Authorization: Bearer <access_token>`, or paste it into **Authorize** above.
    """;

    internal static IServiceCollection AddJoinXApiSwagger(this IServiceCollection services)
    {
        return services.AddOpenApi("v1", options =>
        {
            _ = options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "JoinRpg x-api / x-game-api",
                    Version = "v1",
                    Description = ApiDescription
                };
                return Task.CompletedTask;
            })
            .AddDocumentTransformer(new JwtSecuritySchemeTransformer())
            .AddDocumentTransformer(new XGameApiPathFilter())
            .AddSchemaTransformer(new StrictNumberSchemaTransformer());
        });
    }
    internal static void ConfigureUI(SwaggerUIOptions c)
    {
        c.SwaggerEndpoint("/openapi/v1.json", "JoinRpg x-api / x-game-api v1");
        c.ConfigObject.DeepLinking = true;
    }

    private sealed class JwtSecuritySchemeTransformer : IOpenApiDocumentTransformer
    {
        public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            var securityScheme = new OpenApiSecurityScheme
            {
                Name = "JWT Authentication",
                Description = "Enter JWT Bearer token **_only_**",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
            };

            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[JwtBearerDefaults.AuthenticationScheme] = securityScheme;

            var schemeRef = new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, document);
            document.Security ??= [];
            document.Security.Add(new OpenApiSecurityRequirement { { schemeRef, [] } });

            return Task.CompletedTask;
        }
    }

    private sealed class XGameApiPathFilter : IOpenApiDocumentTransformer
    {
        public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            if (document.Paths is null)
            {
                return Task.CompletedTask;
            }

            foreach (var item in document.Paths.ToList())
            {
                if (!item.Key.ToLower().IsExternalApiPath())
                {
                    _ = document.Paths.Remove(item.Key);
                }
            }

            return Task.CompletedTask;
        }
    }
}
