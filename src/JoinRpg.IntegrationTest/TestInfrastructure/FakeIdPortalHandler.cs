using System.Net;
using System.Security.Cryptography;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using Microsoft.AspNetCore.WebUtilities;

namespace JoinRpg.IntegrationTest.TestInfrastructure;

/// <summary>
/// Вместо IdPortal отвечает Portal'у на discovery и интроспекцию токенов /mcp. Валидация OpenIddict при этом
/// настоящая: claim'ы, по которым Portal судит о правах, получаются из ответа так же, как на проде.
/// </summary>
/// <remarks>Форму настоящего ответа проверяет <c>OAuthIntrospectionScenario</c> в тестах IdPortal.</remarks>
internal sealed class FakeIdPortalHandler(FakeIdPortalTokens tokens) : DelegatingHandler
{
    /// <summary>При интроспекции ключ не нужен, но без единого ключа OpenIddict отвергает конфигурацию целиком.</summary>
    private static readonly object SigningKey = CreateSigningKey();

    private static object CreateSigningKey()
    {
        using var rsa = RSA.Create(2048);
        var parameters = rsa.ExportParameters(includePrivateParameters: false);
        return new
        {
            kty = "RSA",
            use = "sig",
            kid = "test",
            n = WebEncoders.Base64UrlEncode(parameters.Modulus!),
            e = WebEncoders.Base64UrlEncode(parameters.Exponent!),
        };
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri.ShouldNotBeNull();
        var issuer = uri.GetLeftPart(UriPartial.Authority) + "/";
        return uri.AbsolutePath switch
        {
            "/.well-known/openid-configuration" => Json(new
            {
                issuer,
                introspection_endpoint = issuer + "connect/introspect",
                introspection_endpoint_auth_methods_supported = new[] { "client_secret_basic", "client_secret_post" },
                jwks_uri = issuer + ".well-known/jwks",
            }),
            "/.well-known/jwks" => Json(new { keys = new[] { SigningKey } }),
            "/connect/introspect" => Json(tokens.Introspect(await GetToken(request, cancellationToken), issuer)),
            // Остальным клиентам Portal этот обработчик не мешает.
            _ => await base.SendAsync(request, cancellationToken),
        };
    }

    private static async Task<string> GetToken(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var form = await request.Content.ShouldNotBeNull().ReadAsStringAsync(cancellationToken);
        return QueryHelpers.ParseQuery(form)["token"].Single().ShouldNotBeNull();
    }

    private static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
}

/// <summary>Токены, которые «выдал» <see cref="FakeIdPortalHandler"/>.</summary>
internal sealed class FakeIdPortalTokens(string audience)
{
    private readonly Dictionary<string, (UserIdentification UserId, string Scope, ProjectIdentification ProjectId)> tokens = [];

    /// <param name="userId">Кто дал согласие.</param>
    /// <param name="scope">Scope через пробел, как в ответе интроспекции.</param>
    /// <param name="projectId">Проект, выбранный на экране согласия.</param>
    public string Issue(UserIdentification userId, string scope, ProjectIdentification projectId)
    {
        var token = $"token-{Guid.NewGuid():N}";
        tokens.Add(token, (userId, scope, projectId));
        return token;
    }

    public Dictionary<string, object> Introspect(string token, string issuer)
        => tokens.TryGetValue(token, out var issued)
            ? new()
            {
                ["active"] = true,
                ["iss"] = issuer,
                ["aud"] = audience,
                ["sub"] = issued.UserId.ToString(),
                ["scope"] = issued.Scope,
                ["token_usage"] = "access_token",
                ["token_type"] = "Bearer",
                ["client_id"] = "test-client",
                ["exp"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
                ["projects"] = issued.ProjectId.Value.ToString(),
                [Joinrpg.Web.Identity.JoinClaimTypes.DisplayName] = "Мастер Тестовый",
            }
            : new() { ["active"] = false };
}
