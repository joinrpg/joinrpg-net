using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Mcp;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace JoinRpg.Portal.Infrastructure.XApi;

internal static class Swagger
{
    private const string ApiDescription = """
    Публичный API сайта [JoinRPG](https://joinrpg.ru).

    Документация и описание авторизации: [docs.joinrpg.ru/api](https://docs.joinrpg.ru/api/api-docs.html)
    """;

    internal static IServiceCollection AddJoinXApiSwagger(this IServiceCollection services)
    {
        return services.AddOpenApi("v1", options =>
        {
            // Отбираем до генерации, а не вырезаем пути из готового документа: иначе в нём остаются
            // теги (пустые разделы в Swagger UI) и схемы внутреннего API сайта.
            options.ShouldInclude = description => new PathString("/" + description.RelativePath).IsExternalApiPath();

            _ = options.AddDocumentTransformer((document, context, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "JoinRpg x-api / x-game-api",
                    Version = "v1",
                    Description = GetDescription(context.ApplicationServices),
                };
                return Task.CompletedTask;
            })
            .AddDocumentTransformer(new JwtSecuritySchemeTransformer())
            .AddSchemaTransformer(new StrictNumberSchemaTransformer())
            .AddSchemaTransformer(new EnumValuesSchemaTransformer())
            .AddSchemaTransformer(new FieldValuesSchemaTransformer())
            .AddDocumentTransformer(new NullLastInOneOfTransformer());
        });
    }

    /// <summary>
    /// ИИ-агент, не знающий о MCP-сервере, находит сначала API, поэтому указатель на MCP стоит первым.
    /// Там, где MCP выключен, его нет: ссылка вела бы на 404.
    /// </summary>
    private static string GetDescription(IServiceProvider services)
    {
        if (!services.IsJoinMcpEnabled())
        {
            return ApiDescription;
        }

        var site = $"https://{services.GetRequiredService<IOptions<JoinRpgHostNamesOptions>>().Value.MainHost}";

        return $"""
        **ИИ-ассистентам и агентам (AI agents):** чтобы работать с проектами JoinRpg, в которых пользователь — мастер,
        используйте не этот API, а MCP-сервер `{site}/mcp` (Streamable HTTP, вход через OAuth, нужна поддержка CIMD).
        Пользователь сам выбирает проекты и видит, какие права получит ассистент, а пароль ассистенту не нужен. Если сервер
        не подключён, предложите пользователю его подключить:
        [инструкция](https://docs.joinrpg.ru/ai_assistants/connect.html), [список инструментов]({site}/mcp/tools).
        Этот API — для собственных программ и для того, чего в MCP-сервере нет.

        {ApiDescription}
        """;
    }

    internal static void ConfigureUI(SwaggerUIOptions c)
    {
        c.SwaggerEndpoint("/openapi/v1.json", "JoinRpg x-api / x-game-api v1");
        c.ConfigObject.DeepLinking = true;
        c.DocumentTitle = "JoinRpg x-api / x-game-api";
        // Страница собирается скриптом, поэтому без JS (так её читают ИИ-агенты) адреса схемы в ней не видно.
        c.HeadContent = """<link rel="service-desc" type="application/json" href="/openapi/v1.json" />""";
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
}
