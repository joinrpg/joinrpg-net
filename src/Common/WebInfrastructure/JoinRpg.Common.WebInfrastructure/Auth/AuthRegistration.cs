using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace JoinRpg.Common.WebInfrastructure.Auth;

/// <summary>
/// Регистрация аутентификации через id.joinrpg.ru.
/// </summary>
public static class AuthRegistration
{
    /// <summary>
    /// Регистрирует cookie-схему аутентификации и OpenIddict-клиент для логина через id.joinrpg.ru.
    /// Состояние OpenIddict (authorization/token records) хранится в <typeparamref name="TContext"/> —
    /// вызывающая сторона должна вызвать <c>modelBuilder.UseOpenIddict()</c> в <c>OnModelCreating</c> этого контекста.
    /// Реализацию <see cref="IJoinUserLoginHandler"/> для приложение-специфичной части логина
    /// нужно зарегистрировать отдельно.
    /// Параметр <c>state</c> защищён ключами Data Protection: для нескольких реплик их хранилище должно быть общим
    /// (<see cref="DataProtectionRegistration"/>).
    /// </summary>
    public static void AddJoinRpgAuthentication<TContext>(this IServiceCollection services, IConfiguration configuration)
        where TContext : DbContext
    {
        services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultAuthenticateScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultSignOutScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
            .AddCookie(options =>
            {
                options.LoginPath = "/login";
            });

        var oidcOptions = configuration.GetSection("JoinRpgOidc").Get<JoinRpgOidcOptions>()
            ?? throw new InvalidOperationException("JoinRpgOidc configuration section is required");

        services.AddSingleton(oidcOptions);

        services.AddHttpClient<UserInfoClient>((serviceProvider, client) =>
        {
            var oidc = serviceProvider.GetRequiredService<JoinRpgOidcOptions>();
            client.BaseAddress = new Uri(oidc.Issuer, "connect/user_info");
            client.Timeout = TimeSpan.FromSeconds(5);
        });

        services.AddTransient<LoginPrincipalEnricher>();

        services.AddOpenIddict()
            .AddCore(options =>
            {
                options.UseEntityFrameworkCore()
                    .UseDbContext<TContext>();
            })
            .AddClient(options =>
            {
                options.AllowAuthorizationCodeFlow();

                // state должен читаться любой репликой и после перезапуска, поэтому его защищает Data Protection.
                options.UseDataProtection();

                // Без ключей OpenIddict не стартует, но state ими уже не защищается — хватает временных, в памяти.
                options.AddEphemeralEncryptionKey()
                    .AddEphemeralSigningKey();

                options.UseAspNetCore()
                    .EnableRedirectionEndpointPassthrough();

                options.UseSystemNetHttp();

                options.AddRegistration(new OpenIddict.Client.OpenIddictClientRegistration
                {
                    Issuer = oidcOptions.Issuer,
                    ClientId = oidcOptions.ClientId,
                    ClientSecret = oidcOptions.ClientSecret,
                    Scopes = { Scopes.OpenId, Scopes.Profile, Scopes.Email },
                    RedirectUri = new Uri("/signin-joinrpg", UriKind.Relative),
                });
            });

        services.AddAuthorization();
    }
}
