using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace JoinRpg.Portal.Infrastructure.Authentication;

/// <summary>
/// Вход и выход через IdPortal (#6380): Portal — обычный OIDC-клиент, authorization code + PKCE.
/// </summary>
/// <remarks>
/// Из токена нужен только id пользователя. Всё остальное Portal читает из БД и выдаёт ту же cookie, что и форма входа,
/// поэтому сессии не зависят от того, как пользователь вошёл.
/// </remarks>
public static class IdPortalLogin
{
    public const string AuthenticationScheme = "JoinRpgIdPortal";
    public const string CallbackPath = "/signin-joinrpg";
    public const string SignedOutCallbackPath = "/signout-callback-joinrpg";
    public const string LoginFailedPath = "/Account/LoginFailed";

    /// <summary>Отметка в <c>state</c>, что вход уже начинали заново: второй раз подряд не повторяем.</summary>
    private const string RetryKey = "joinrpg.retry";

    private const string HomePath = "/";

    /// <summary>Регистрирует схему, если задан <see cref="IdPortalLoginOptions.ClientId"/>. Без него всё работает по-старому.</summary>
    public static IServiceCollection AddIdPortalLogin(
        this IServiceCollection services, IConfigurationSection section, JoinRpgHostNamesOptions hostNames)
    {
        _ = services.Configure<IdPortalLoginOptions>(section);

        if (section.Get<IdPortalLoginOptions>() is not { IsEnabled: true } client)
        {
            return services;
        }

        if (string.IsNullOrWhiteSpace(client.ClientSecret))
        {
            throw new InvalidOperationException(
                $"Задан {IdPortalLoginOptions.SectionName}:{nameof(client.ClientId)}, но не задан {nameof(client.ClientSecret)}");
        }

        _ = services.AddAuthentication()
            // displayName: null — иначе схема появилась бы среди кнопок соцсетей, см. GetExternalAuthenticationSchemesAsync
            .AddOpenIdConnect(AuthenticationScheme, displayName: null, options =>
            {
                options.Authority = $"https://{hostNames.IdHost}/";
                options.ClientId = client.ClientId;
                options.ClientSecret = client.ClientSecret;

                options.ResponseType = OpenIdConnectResponseType.Code;
                options.ResponseMode = OpenIdConnectResponseMode.Query;
                options.Scope.Clear();
                options.Scope.Add(OpenIdConnectScope.OpenId);
                options.MapInboundClaims = false;
                options.DisableTelemetry = true;

                options.CallbackPath = CallbackPath;
                options.SignedOutCallbackPath = SignedOutCallbackPath;
                // Выход GET-запросом извне: разлогинить могла бы чужая ссылка
                options.RemoteSignOutPath = PathString.Empty;

                // По умолчанию минута. Начало входа и выход ждут ещё меньше, см. IsIdPortalAvailableAsync
                options.BackchannelTimeout = TimeSpan.FromSeconds(10);

                options.Events = new OpenIdConnectEvents
                {
                    OnTicketReceived = SignInToPortalAsync,
                    OnRemoteFailure = HandleRemoteFailureAsync,
                    OnRedirectToIdentityProviderForSignOut = context =>
                    {
                        // Сам обработчик его не передаёт, а IdPortal без него запрос отклоняет
                        context.ProtocolMessage.ClientId = context.Options.ClientId;
                        return Task.CompletedTask;
                    },
                    OnSignedOutCallbackRedirect = context =>
                    {
                        // Адрес открыли без state или с чужим: обработчик ответил бы пустой страницей
                        if (string.IsNullOrEmpty(context.Properties?.RedirectUri))
                        {
                            context.Response.Redirect(HomePath);
                            context.HandleResponse();
                        }
                        return Task.CompletedTask;
                    },
                };
            });

        return services;
    }

    /// <summary>
    /// Вместо внешнего входа Portal: форма из давно открытой вкладки начинает обычный вход.
    /// Antiforgery не нужен — это только редирект.
    /// </summary>
    public static IEndpointConventionBuilder MapIdPortalLoginForExternalLoginForm(this IEndpointRouteBuilder endpoints)
        => endpoints.MapPost("/Account/PerformExternalLogin", async (HttpContext context) =>
        {
            var returnUrl = context.Request.HasFormContentType
                ? (await context.Request.ReadFormAsync(context.RequestAborted))["returnUrl"].FirstOrDefault()
                : null;
            await ChallengeIdPortalAsync(context, returnUrl);
        }).DisableAntiforgery();

    /// <summary>Отправляет браузер на вход в IdPortal, а если тот недоступен — на страницу ошибки.</summary>
    public static Task ChallengeIdPortalAsync(this HttpContext context, string? returnUrl)
        => ChallengeAsync(context, returnUrl, isRetry: false);

    /// <summary>
    /// Отправляет браузер на страницу выхода IdPortal, а если тот недоступен — на главную.
    /// Сессию Portal не трогает: её завершает вызывающий.
    /// </summary>
    public static async Task SignOutIdPortalAsync(this HttpContext context, string? returnUrl)
    {
        if (!await IsIdPortalAvailableAsync(context, metadata => metadata.EndSessionEndpoint))
        {
            context.Response.Redirect(HomePath);
            return;
        }

        await context.SignOutAsync(
            AuthenticationScheme, new AuthenticationProperties { RedirectUri = GetSafeReturnUrl(returnUrl) });
    }

    private static async Task ChallengeAsync(HttpContext context, string? returnUrl, bool isRetry)
    {
        var properties = new AuthenticationProperties { RedirectUri = GetSafeReturnUrl(returnUrl) };
        if (isRetry)
        {
            properties.Items[RetryKey] = bool.TrueString;
        }

        if (!await IsIdPortalAvailableAsync(context, metadata => metadata.AuthorizationEndpoint))
        {
            RedirectToLoginFailed(context, LoginFailureReason.IdPortalUnavailable, properties.RedirectUri);
            return;
        }

        await context.ChallengeAsync(AuthenticationScheme, properties);
    }

    /// <summary>
    /// Есть ли в метаданных IdPortal нужный адрес: без него обработчик не знает, куда отправить браузер, и падает.
    /// Сам он возьмёт метаданные из того же кеша.
    /// </summary>
    /// <remarks>
    /// Пока кеш пуст, запросы идут за метаданными по одному. Без общего предела их ожидания складывались бы,
    /// и при зависшем IdPortal анонимные запросы заняли бы весь лимит (<see cref="AnonymousRateLimiterExtensions"/>).
    /// </remarks>
    private static async Task<bool> IsIdPortalAvailableAsync(HttpContext context, Func<OpenIdConnectConfiguration, string?> getEndpoint)
    {
        var services = context.RequestServices;
        var timeout = services.GetRequiredService<IOptions<IdPortalLoginOptions>>().Value.MetadataTimeout;
        var configurationManager = services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(AuthenticationScheme).ConfigurationManager!;

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        cancellation.CancelAfter(timeout);
        try
        {
            // Токен отменяет только ожидание очереди: саму загрузку, общую для всех, менеджер не прерывает. Поэтому ещё и WaitAsync
            var metadata = await configurationManager.GetConfigurationAsync(cancellation.Token).WaitAsync(cancellation.Token);
            if (string.IsNullOrEmpty(getEndpoint(metadata)))
            {
                GetLogger(context).LogError("В метаданных IdPortal нет адреса входа или выхода, запрос {requestPath}", context.Request.Path);
                return false;
            }
            return true;
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Браузер закрыл соединение, ответ никто не увидит
            return false;
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            GetLogger(context).LogError(exception, "Не удалось получить метаданные IdPortal, предел ожидания {timeout}", timeout);
            return false;
        }
    }

    private static async Task SignInToPortalAsync(TicketReceivedContext context)
    {
        // Ответ всегда свой: иначе обработчик записал бы пользователя ещё и в cookie внешнего входа, а её читает привязка ВК
        context.HandleResponse();

        var services = context.HttpContext.RequestServices;
        var signInManager = services.GetRequiredService<JoinSignInManager>();
        var returnUrl = GetSafeReturnUrl(context.ReturnUri);

        var subject = context.Principal?.FindFirst("sub")?.Value;
        var user = UserIdentification.TryParse(subject, provider: null, out var userId)
            ? await services.GetRequiredService<JoinUserManager>().FindByIdAsync(userId.Value.ToString())
            : null;

        if (user is null || !await signInManager.CanSignInAsync(user))
        {
            // Заново не начинаем: сессия IdPortal жива, и вход зациклился бы
            GetLogger(context.HttpContext).LogWarning(
                "IdPortal впустил {subject}, но в Portal войти нельзя, пользователь найден: {userFound}", subject, user is not null);
            RedirectToLoginFailed(context.HttpContext, LoginFailureReason.AccountNotAllowed, returnUrl);
            return;
        }

        await signInManager.SignInAsync(user, isPersistent: true);
        context.Response.Redirect(returnUrl);
    }

    private static async Task HandleRemoteFailureAsync(RemoteFailureContext context)
    {
        context.HandleResponse();
        var returnUrl = context.Properties?.RedirectUri;

        if (IsCorrelationFailure(context.Failure) && context.Properties?.Items.ContainsKey(RetryKey) != true)
        {
            // Состояние входа живёт 15 минут в cookie одного браузера, а письмо о регистрации могли открыть через час
            // или на телефоне. Сессия IdPortal уже есть, поэтому второй заход пройдёт незаметно
            GetLogger(context.HttpContext).LogInformation("Состояние входа через IdPortal потеряно, начинаем вход заново");
            await ChallengeAsync(context.HttpContext, returnUrl, isRetry: true);
            return;
        }

        GetLogger(context.HttpContext).LogWarning(context.Failure, "Вход через IdPortal не удался");
        RedirectToLoginFailed(context.HttpContext, LoginFailureReason.Unknown, returnUrl);
    }

    /// <summary>
    /// Нет correlation-cookie. Своего типа у этой ошибки нет, только текст. Он закреплён тестом на настоящем обработчике.
    /// </summary>
    public static bool IsCorrelationFailure(Exception? failure) => failure?.Message == "Correlation failed.";

    private static void RedirectToLoginFailed(HttpContext context, LoginFailureReason reason, string? returnUrl)
        => context.Response.Redirect(LoginFailedPath + QueryString.Create(new Dictionary<string, string?>
        {
            ["reason"] = reason.ToString(),
            ["returnUrl"] = GetSafeReturnUrl(returnUrl),
        }));

    /// <summary>Локальный путь или главная. Кириллицу экранируем: в заголовке Location ей нельзя, и ответ упал бы.</summary>
    private static string GetSafeReturnUrl(string? returnUrl)
        => ReturnUrlValidator.GetLocalPath(returnUrl) is { } path ? UriHelper.Encode(new Uri(path, UriKind.Relative)) : HomePath;

    private static ILogger GetLogger(HttpContext context)
        => context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IdPortalLogin));
}
