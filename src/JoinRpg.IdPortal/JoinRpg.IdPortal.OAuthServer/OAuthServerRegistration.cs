using System.Collections.Immutable;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using JoinRpg.Common.EntityFrameworkCore;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Common.WebInfrastructure.Job;
using JoinRpg.Data.Interfaces;
using JoinRpg.IdPortal.OAuthServer.Cimd;
using JoinRpg.Interfaces;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace JoinRpg.IdPortal.OAuthServer;

public static class OAuthServerRegistration
{
    private const string OpenIddictPolicy = "OpenIddictPolicy";

    /// <summary>Срок жизни refresh-токена. От него же считается, сколько хранить погашенные: <see cref="PruneOAuthTokensJob"/>.</summary>
    internal static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(90);

    public static WebApplicationBuilder AddJoinOAuthServer(this WebApplicationBuilder builder)
    {
        builder.Services.AddOptions<OAuthServerOptions>();
        builder.Services.AddExceptionHandler<OAuthProtocolExceptionHandler>();

        var oauthOptions = builder.Configuration.GetSection("OAuthServer").Get<OAuthServerOptions>();
        var certOptions = oauthOptions?.Certificates;

        // Нужны здесь же, а не через IOptions: RegisterResources выполняется на этапе
        // регистрации, когда провайдера ещё нет.
        var hostNames = builder.Configuration.GetSection("JoinRpgHostNames").Get<JoinRpgHostNamesOptions>()
            ?? throw new InvalidOperationException("Секция JoinRpgHostNames обязательна");

        builder.Services.AddJoinEfCoreDbContext<IdPortalDbContext>(builder.Configuration, builder.Environment, "IdPortal",
            options =>
        {
            // Register the entity sets needed by OpenIddict.
            options.UseOpenIddict();
        });

        builder.Services.AddOpenIddict()

            // Register the OpenIddict core components.
            .AddCore(options =>
            {
                // Configure OpenIddict to use the Entity Framework Core stores and models.
                options.UseEntityFrameworkCore()
                       .UseDbContext<IdPortalDbContext>();

                // Клиенты с client_id в виде HTTPS-URL (CIMD, ADR012 §3) резолвятся из
                // скачанного документа, а не только из таблицы приложений. Подмена менеджера
                // покрывает и authorize, и token разом — см. CimdApplicationManager.
                options.ReplaceApplicationManager<OpenIddictEntityFrameworkCoreApplication, CimdApplicationManager>();
            }

            );

        builder.Services.AddCimdSupport(builder.Configuration);

        builder.Services.AddOpenIddict()

            // Register the OpenIddict server components.
            .AddServer(options =>
            {
                options
                    .SetAuthorizationEndpointUris("connect/authorize")
                    .SetTokenEndpointUris("connect/token") // Внутри фреймворка
                    .SetUserInfoEndpointUris("connect/user_info")
                    // Portal проверяет MCP-токены интроспекцией, а не локально по JWKS
                    // (ADR012 §5 — ради мгновенного отзыва). Вызывать эндпоинт может только
                    // клиент с Permissions.Endpoints.Introspection, см. OAuthClientService.
                    .SetIntrospectionEndpointUris("connect/introspect")
                    ;


                options.AllowAuthorizationCodeFlow()
                       .RequireProofKeyForCodeExchange();

                // RequireProofKeyForCodeExchange требует PKCE, но не ограничивает метод, и
                // сервер рекламировал ещё и plain. При plain code_verifier едет в
                // authorize-запросе открытым текстом — защита от перехвата кода почти нулевая.
                // OAuth 2.1 и ADR012 §3 требуют S256.
                options.Configure(serverOptions =>
                    serverOptions.CodeChallengeMethods.Remove(OpenIddictConstants.CodeChallengeMethods.Plain));

                options.AllowRefreshTokenFlow();
                options.SetRefreshTokenLifetime(RefreshTokenLifetime);

                options.RegisterScopes(Scopes.OpenId, Scopes.Email, Scopes.Phone, Scopes.Profile, Scopes.OfflineAccess,
                    JoinRpgScopes.Read, JoinRpgScopes.CharactersWrite, JoinRpgScopes.CommentsWrite, JoinRpgScopes.PlotsWrite);

                // RFC 8707. Ресурс надо объявить, иначе ValidateResources отвечает
                // invalid_target (ID2190) — это отдельная проверка от прав rsrc: у клиента,
                // и нужны обе. MCP-клиент присылает resource безусловно, так что без этого
                // флоу обрывается на authorize, не доходя до токена.
                options.RegisterResources(JoinRpgResources.Mcp(hostNames));

                options.AddMcpScopeLimiter();
                options.AddMcpRefreshTokenIssuer();
                options.AddEndSession();

                // §5 драфта: клиент обязан узнать о поддержке CIMD из метаданных, иначе он
                // не станет и пробовать. Декларативного способа добавить своё поле в discovery
                // в OpenIddict нет — только обработчик события.
                options.AddEventHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>(
                    configuration => configuration.UseInlineHandler(eventContext =>
                    {
                        eventContext.Metadata[CimdRegistration.SupportedMetadataParameter] = true;

                        // CIMD-клиенты публичные: на token endpoint они приходят без аутентификации (#6711).
                        // private_key_jwt не объявляем: ключи клиентов (jwks_uri) мы не читаем, а ChatGPT,
                        // увидев его, предпочтёт его способу none и получит invalid_client.
                        eventContext.TokenEndpointAuthenticationMethods.Add(ClientAuthenticationMethods.None);
                        eventContext.TokenEndpointAuthenticationMethods.Remove(ClientAuthenticationMethods.PrivateKeyJwt);
                        return default;
                    })
                    // После встроенных обработчиков: они заполняют список способов аутентификации.
                    .SetOrder(int.MaxValue));

                if (certOptions?.Signing?.Base64 is { } signingBase64)
                {
                    options.AddSigningCertificate(X509CertificateLoader.LoadPkcs12(
                        Convert.FromBase64String(signingBase64),
                        certOptions.Signing.Password));
                }
                else
                {
                    options.AddDevelopmentSigningCertificate();
                }

                if (certOptions?.Encryption?.Base64 is { } encryptionBase64)
                {
                    options.AddEncryptionCertificate(X509CertificateLoader.LoadPkcs12(
                        Convert.FromBase64String(encryptionBase64),
                        certOptions.Encryption.Password));
                }
                else
                {
                    options.AddDevelopmentEncryptionCertificate();
                }

                // Register the ASP.NET Core host and configure the ASP.NET Core options.
                options.UseAspNetCore()
                       .EnableAuthorizationEndpointPassthrough()
                       .EnableUserInfoEndpointPassthrough()
                       .EnableEndSessionEndpointPassthrough();
            })
                .AddValidation(options =>
                {
                    // Import the configuration from the local OpenIddict server instance.
                    options.UseLocalServer();

                    // Register the ASP.NET Core host.
                    options.UseAspNetCore();
                });

        builder.Services.AddScoped<IOAuthClientService, OAuthClientService>();
        builder.Services.AddScoped<IOAuthConsentService, OAuthConsentService>();
        builder.Services.AddScoped<IConnectedAppsService, ConnectedAppsService>();
        builder.Services.AddJob<PruneOAuthTokensJob>();

        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy(OpenIddictPolicy, policy =>
            {
                policy.AddAuthenticationSchemes(
                    OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);

                policy.RequireAuthenticatedUser();
            });
        });

        return builder;
    }

    /// <summary>
    /// Эндпоинты протокола OAuth/OIDC (<c>connect/*</c>) и метаданные (<c>.well-known/*</c>):
    /// их читают программы, поэтому HTML-страница ошибки им не подходит.
    /// </summary>
    public static bool IsProtocolPath(PathString path)
        => path.StartsWithSegments("/connect") || path.StartsWithSegments("/.well-known");

    public static WebApplication MapJoinOAuthServer(this WebApplication app)
    {
        app.MapMethods("connect/authorize", [HttpMethods.Get, HttpMethods.Post], AuthorizeMethod);
        app.MapGet("connect/user_info", GetUserInfoMethod)
            .RequireAuthorization(OpenIddictPolicy);
        app.MapMethods(EndSession.EndpointPath, [HttpMethods.Get, HttpMethods.Post], EndSession.EndSessionMethod);
        return app;
    }

    internal async static Task<Results<ForbidHttpResult, Ok<Dictionary<string, object?>>>> GetUserInfoMethod(
        ClaimsPrincipal user,
        IUserRepository userRepository,
        IOptions<JoinRpgHostNamesOptions> hostNameOptions,
        IAvatarLoader avatarLoader
        )
    {
        if (!UserIdentification.TryParse(user.FindFirst(Claims.Subject)?.Value, provider: null, out var id))
        {
            return TypedResults.Forbid();
        }

        var userInfo = await userRepository.GetRequiredUserInfoExtended(id);
        var claims = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [Claims.Subject] = id.ToString(),
            [Claims.PreferredUsername] = userInfo.DisplayName.DisplayName,
            [Claims.Profile] = $"https://{hostNameOptions.Value.IdHost}/user/{id.Value}",
        };

        if (user.HasScope(Scopes.Email))
        {
            claims[Claims.Email] = userInfo.Email.Value;
            claims[Claims.EmailVerified] = userInfo.EmailConfirmed;
        }

        if (user.HasScope(Scopes.Phone))
        {
            claims[Claims.PhoneNumber] = userInfo.PhoneNumber;
            claims[Claims.PhoneNumberVerified] = userInfo.PhoneNumberConfirmed;
        }

        if (user.HasScope(Scopes.Profile))
        {
            claims[Claims.Name] = userInfo.UserFullName.FullName;
            claims[Claims.GivenName] = userInfo.UserFullName.BornName?.Value;
            claims[Claims.FamilyName] = userInfo.UserFullName.SurName?.Value;
            claims[Claims.MiddleName] = userInfo.UserFullName.FatherName?.Value;

            if (userInfo.Social.Telegram?.PrettyName is { } prettyName)
            {
                claims["telegram"] = prettyName.Value;
            }

            if (userInfo.Social.Telegram is { IsVerified: true, ChatId: { } chatId })
            {
                claims["telegram_chat_id"] = chatId.Value;
            }

            if (userInfo.BirthDate is { } birthDate)
            {
                claims[Claims.Birthdate] = birthDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            if (userInfo.SelectedAvatarId is not null)
            {
                var avatarInfo = await avatarLoader.GetAvatar(userInfo.SelectedAvatarId, 64);
                claims[Claims.Picture] = avatarInfo.Uri;
            }
        }

        return TypedResults.Ok(claims);
    }

    private async static Task<Results<ChallengeHttpResult, RedirectHttpResult, SignInHttpResult>> AuthorizeMethod(
        HttpContext context,
        IOpenIddictApplicationManager applicationManager,
        IOpenIddictAuthorizationManager authorizationManager,
        ICurrentUserAccessor currentUserAccessor,
        IOptions<JoinRpgHostNamesOptions> hostNameOptions)
    {

        var principal = (await context.AuthenticateAsync())?.Principal;
        if (principal is not { Identity.IsAuthenticated: true })
        {
            var properties = new AuthenticationProperties
            {
                RedirectUri = context.Request.GetEncodedUrl()
            };

            return TypedResults.Challenge(properties);
        }

        var request = context.GetOpenIddictServerRequest();
        if (request?.IsAuthorizationCodeFlow() != true || request.ClientId is null)
        {
            throw new NotImplementedException("The specified grant is not implemented.");
        }

        // CIMD-клиент живёт как документ по URL, строки в БД у него изначально нет. Заводим её
        // здесь — то есть уже после аутентификации, чтобы анонимный запрос на authorize не мог
        // засорять таблицу приложений произвольными URL. Строка обязательна: у Authorizations
        // и Tokens внешний ключ на приложение, без неё токены не связались бы с клиентом и не
        // работали бы ни отзыв, ни список подключённых приложений.
        if (applicationManager is CimdApplicationManager cimdManager)
        {
            _ = await cimdManager.EnsurePersistedAsync(request.ClientId, context.RequestAborted);
        }

        // Note: the client credentials are automatically validated by OpenIddict:
        // if client_id or client_secret are invalid, this action won't be invoked.
        var application = await applicationManager.FindByClientIdAsync(request.ClientId) ??
            throw new InvalidOperationException("The application cannot be found.");
        var applicationId = await applicationManager.GetIdAsync(application) ??
            throw new InvalidOperationException("The application has no id.");

        // ToString() типизированного идентификатора даёт «UserId(3)», и это значение уезжает
        // не только в claim sub, но и в поле Subject авторизации в БД, по которому потом
        // ищется выданное согласие (см. FindMatchingAuthorizationAsync ниже). Менять формат
        // нельзя, не потеряв все существующие согласия, а по OIDC sub и так строка
        // произвольного вида. Читатели обязаны разбирать его через UserIdentification.TryParse,
        // который принимает и «UserId(3)», и «3».
        var subject = currentUserAccessor.UserIdentification.ToString();
        var requestedScopes = request.GetScopes();

        var hasJoinRpgScopes = requestedScopes.Any(JoinRpgScopes.IsJoinRpgScope);

        // Согласие (ADR012 §4) нужно для joinrpg.* и для любого CIMD-клиента: его никто не
        // проверял, а id, имя и ссылку на профиль он получает при любом наборе scope. Клиентов,
        // заведённых администратором, при входе только с OIDC-scope не спрашиваем.
        var requiresConsent = hasJoinRpgScopes
            || await CimdApplicationManager.IsCimdOriginAsync(applicationManager, application, context.RequestAborted);

        int[] grantedProjectIds = [];
        if (requiresConsent)
        {
            if (context.Request.Query[OAuthConsent.ConsentParameter] == OAuthConsent.Denied)
            {
                return TypedResults.Redirect(BuildAccessDeniedRedirectUri(request));
            }

            // Согласие здесь только читается. Записать его может исключительно страница
            // согласия, POST-ом с antiforgery-токеном (см. OAuthConsent): иначе выдать доступ
            // к чужим проектам можно было бы одной ссылкой вида «...&consent=granted».
            var existingAuthorization = await FindMatchingAuthorizationAsync(
                authorizationManager, subject, applicationId, requestedScopes);

            if (existingAuthorization is null)
            {
                // No consent on file yet for this client/scope combination — ask the user.
                return TypedResults.Redirect($"/oauth/consent{context.Request.QueryString}");
            }

            // Под запрос без joinrpg.* может подойти и более широкое согласие — проекты из него
            // в такой токен не попадают.
            if (hasJoinRpgScopes)
            {
                grantedProjectIds = OAuthConsent.ReadGrantedProjects(
                    await authorizationManager.GetPropertiesAsync(existingAuthorization));
            }
        }

        // Create a new ClaimsIdentity containing the claims that
        // will be used to create an id_token, a token or a code.
        var identity = new ClaimsIdentity(TokenValidationParameters.DefaultAuthenticationType, Claims.Name, Claims.Role);

        identity.SetClaim(Claims.Subject, subject);
        identity.SetScopes(requestedScopes);

        if (hasJoinRpgScopes)
        {
            // Аудитория токена (RFC 8707). Portal требует её в AddAudiences, и спека MCP
            // обязывает ресурс проверять, что токен выписан именно ему. Значение прибито к
            // нашему /mcp, а не взято из запроса: joinrpg.*-токен больше нигде не применим, а
            // клиент, попросивший чужой resource, и так отлетит на ValidateResourcePermissions.
            identity.SetResources(JoinRpgResources.Mcp(hostNameOptions.Value));

            AddUserHeaderClaims(identity, principal);
        }

        if (grantedProjectIds.Length > 0)
        {
            identity.SetClaim(OAuthConsent.ProjectsClaimType, OAuthConsent.FormatProjectIds(grantedProjectIds));
        }

        identity.SetDestinations(GetDestinations);

        return TypedResults.SignIn(new ClaimsPrincipal(identity), authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    /// <summary>
    /// Имя и аватарка пользователя для <c>ICurrentUserAccessor</c> в Portal (ADR026 §1): без них под
    /// MCP-токеном падают <c>DisplayName</c> и <c>ToUserInfoHeader()</c>. Берутся из cookie IdPortal,
    /// куда их кладёт <c>ClaimInfoBuilder</c> через <c>GetClaimsAsync</c>, — те же claims и в том же
    /// виде, что у cookie Portal и JWT x-api, поэтому Portal разбирает их одним кодом.
    /// </summary>
    /// <remarks>
    /// Устаревают до повторной авторизации клиента: refresh переиспользует этот principal, а
    /// refresh-токены rolling со sliding expiration, так что активный клиент может не
    /// переавторизовываться вовсе. По той же причине токены, выданные до появления этих claims,
    /// их так и не получат. Cookie IdPortal пересобирается раз в интервал SecurityStampValidator
    /// (по умолчанию 30 минут) — на фоне сказанного это не важно. Email из cookie сюда не
    /// копируется — шапке он не нужен, а клиенту отдаётся только по scope email через user_info.
    /// </remarks>
    public static void AddUserHeaderClaims(ClaimsIdentity identity, ClaimsPrincipal source)
    {
        foreach (var claimType in JoinClaimTypes.UserHeaderClaimTypes)
        {
            if (source.FindFirst(claimType)?.Value is { } value)
            {
                identity.SetClaim(claimType, value);
            }
        }
    }

    /// <summary>
    /// Куда попадает каждый claim. Claim без destinations OpenIddict в токены не кладёт вовсе.
    /// </summary>
    private static IEnumerable<string> GetDestinations(Claim claim) => claim.Type switch
    {
        Claims.Subject
            => [Destinations.AccessToken, Destinations.IdentityToken],
        Claims.Name when claim.Subject?.HasScope(Scopes.Profile) == true
            => [Destinations.AccessToken, Destinations.IdentityToken],
        OAuthConsent.ProjectsClaimType
            => [Destinations.AccessToken],
        // Сюда же попадают claims шапки (AddUserHeaderClaims) — только в access-токен: он зашифрован
        // (encryption-сертификат), и прочитать его может лишь resource server из аудитории — через
        // интроспекцию. В id_token имя не уходит: клиенту оно не нужно, а id_token не шифруется.
        _ => [Destinations.AccessToken]
    };

    private static string BuildAccessDeniedRedirectUri(OpenIddictRequest request)
    {
        var redirectUri = request.RedirectUri ?? throw new InvalidOperationException("The authorization request has no redirect_uri.");
        var parameters = new Dictionary<string, string?> { ["error"] = Errors.AccessDenied };
        if (request.State is { } state)
        {
            parameters["state"] = state;
        }
        return QueryHelpers.AddQueryString(redirectUri, parameters);
    }

    private async static Task<object?> FindMatchingAuthorizationAsync(
        IOpenIddictAuthorizationManager authorizationManager,
        string subject,
        string applicationId,
        ImmutableArray<string> requestedScopes)
    {
        await foreach (var authorization in authorizationManager.FindAsync(
            subject: subject,
            client: applicationId,
            status: Statuses.Valid,
            type: AuthorizationTypes.Permanent,
            scopes: null))
        {
            var grantedScopes = await authorizationManager.GetScopesAsync(authorization);
            if (requestedScopes.All(grantedScopes.Contains))
            {
                return authorization;
            }
        }

        return null;
    }

}
