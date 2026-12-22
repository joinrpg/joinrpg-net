using System.Text;
using Joinrpg.Web.Identity;
using JoinRpg.Common.PrimitiveTypes;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Test.Identity;

/// <summary>
/// Регистрация по email/паролю, общая для Portal и IdPortal (#6378).
/// </summary>
public class AccountRegistrationServiceTest
{
    private const string ExistingEmail = "player@example.com";
    private const string Password = "Password123!";

    [Fact]
    public async Task Register_ExistingEmailWithSpaces_ReturnsAlreadyRegistered_DoesNotCreate()
    {
        var (service, store, emails) = Create();

        var result = await service.RegisterAsync($"  {ExistingEmail} ", Password, returnUrl: null);

        result.ShouldBe(new RegistrationResult.AlreadyRegistered(ExistingEmail));
        store.CreatedUsers.ShouldBeEmpty();
        emails.ConfirmEmails.ShouldBeEmpty();
    }

    [Fact]
    public async Task Register_NewEmail_CreatesUser_SendsConfirmationWithBase64UrlCode()
    {
        var (service, store, emails) = Create();

        var result = await service.RegisterAsync(" new-player@example.com ", Password, returnUrl: "/game/1?tab=claims");

        var created = result.ShouldBeOfType<RegistrationResult.Created>();
        created.User.UserName.ShouldBe("new-player@example.com");
        store.CreatedUsers.ShouldBe([created.User]);
        created.User.EmaiLConfirmed.ShouldBeFalse();

        var (user, url) = emails.ConfirmEmails.ShouldHaveSingleItem();
        user.ShouldBe(created.User);
        url.ShouldNotContain("&amp;");
        var link = FakeLinkBuilder.Parse(url);
        link.UserId.ShouldBe(new UserIdentification(created.User.Id));
        link.ReturnUrl.ShouldBe("/game/1?tab=claims");
        Should.NotThrow(() => WebEncoders.Base64UrlDecode(link.Code));
    }

    [Fact]
    public async Task Register_EmailWithDotBeforeAt_Fails_DoesNotCreate()
    {
        // Identity такой адрес пропускает, а почтовый сервис отвергнет — письмо подтверждения не уйдёт (#4936)
        var (service, store, emails) = Create();

        var result = await service.RegisterAsync("new.player.@example.com", Password, returnUrl: null);

        var failed = result.ShouldBeOfType<RegistrationResult.Failed>();
        failed.Result.Errors.ShouldHaveSingleItem().Description.ShouldBe("Некорректный email");
        store.CreatedUsers.ShouldBeEmpty();
        emails.ConfirmEmails.ShouldBeEmpty();
    }

    [Fact]
    public async Task ConfirmEmail_WithCodeFromLetter_Confirms()
    {
        var (service, _, emails) = Create();
        var created = (RegistrationResult.Created)await service.RegisterAsync("new-player@example.com", Password, returnUrl: null);
        var link = FakeLinkBuilder.Parse(emails.ConfirmEmails.ShouldHaveSingleItem().CallbackUrl);

        var confirmed = await service.ConfirmEmailAsync(link.UserId, link.Code);

        confirmed.ShouldBeTrue();
        created.User.EmaiLConfirmed.ShouldBeTrue();
    }

    [Fact]
    public async Task ConfirmEmail_WithRawToken_Confirms()
    {
        // Письма, отправленные Portal до общего сервиса, содержат сырой токен без Base64Url
        var (service, store, _) = Create();
        var token = await store.UserManager.GenerateEmailConfirmationTokenAsync(store.ExistingUser);

        var confirmed = await service.ConfirmEmailAsync(new UserIdentification(store.ExistingUser.Id), token);

        confirmed.ShouldBeTrue();
        store.ExistingUser.EmaiLConfirmed.ShouldBeTrue();
    }

    [Fact]
    public async Task ConfirmEmail_WithRawProdLikeToken_ConfirmsViaFallback()
    {
        // Прод выдаёт токен DataProtectorTokenProvider — стандартный Base64 с '+', '/' и '='.
        // Он сам успешно декодируется как Base64Url в мусор, и подтвердить должна вторая попытка — сырым кодом.
        var (service, store, _) = Create(new FixedTokenProvider());
        Should.NotThrow(() => WebEncoders.Base64UrlDecode(FixedTokenProvider.Token));

        var confirmed = await service.ConfirmEmailAsync(new UserIdentification(store.ExistingUser.Id), FixedTokenProvider.Token);

        confirmed.ShouldBeTrue();
        store.ExistingUser.EmaiLConfirmed.ShouldBeTrue();
    }

    [Fact]
    public async Task ConfirmEmail_WithWrongCode_ReturnsFalse()
    {
        var (service, store, _) = Create();
        var token = await store.UserManager.GenerateEmailConfirmationTokenAsync(store.ExistingUser);
        var wrongToken = token == "000000" ? "111111" : "000000";

        var confirmed = await service.ConfirmEmailAsync(new UserIdentification(store.ExistingUser.Id), WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(wrongToken)));

        confirmed.ShouldBeFalse();
        store.ExistingUser.EmaiLConfirmed.ShouldBeFalse();
    }

    [Fact]
    public async Task ConfirmEmail_UnknownUser_ReturnsFalse()
    {
        var (service, _, _) = Create();

        var confirmed = await service.ConfirmEmailAsync(new UserIdentification(999), "MTIzNDU2");

        confirmed.ShouldBeFalse();
    }

    private static (AccountRegistrationService Service, FakeUserStore Store, CaptureAccountEmailService Emails) Create(IUserTwoFactorTokenProvider<JoinIdentityUser>? tokenProvider = null)
    {
        tokenProvider ??= new EmailTokenProvider<JoinIdentityUser>();
        var store = new FakeUserStore();
        var emails = new CaptureAccountEmailService();
        var userManager = new JoinUserManager(
            store,
            Options.Create(CreateIdentityOptions(tokenProvider)),
            new PasswordHasher<JoinIdentityUser>(),
            [],
            [],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            new StubServiceProvider(tokenProvider),
            NullLogger<JoinUserManager>.Instance,
            emails);
        store.UserManager = userManager;
        var service = new AccountRegistrationService(userManager, emails, new FakeLinkBuilder(), NullLogger<AccountRegistrationService>.Instance);
        return (service, store, emails);
    }

    private static IdentityOptions CreateIdentityOptions(IUserTwoFactorTokenProvider<JoinIdentityUser> tokenProvider)
    {
        var options = new IdentityOptions();
        // Как в ExternalLoginFlowServiceTest: стаб IServiceProvider отдаёт EmailTokenProvider вместо "Default"
        options.Tokens.EmailConfirmationTokenProvider = "Email";
        options.Tokens.ProviderMap.Add("Email", new TokenProviderDescriptor(tokenProvider.GetType()));
        return options;
    }

    private sealed class StubServiceProvider(IUserTwoFactorTokenProvider<JoinIdentityUser> tokenProvider) : IServiceProvider
    {
        public object? GetService(Type serviceType)
            => serviceType == tokenProvider.GetType() ? tokenProvider : null;
    }

    /// <summary>Выдаёт и принимает один токен в формате прода (стандартный Base64).</summary>
    private sealed class FixedTokenProvider : IUserTwoFactorTokenProvider<JoinIdentityUser>
    {
        public const string Token = "CfDJ8+ab/cdE0g==";

        public Task<string> GenerateAsync(string purpose, UserManager<JoinIdentityUser> manager, JoinIdentityUser user) => Task.FromResult(Token);

        public Task<bool> ValidateAsync(string purpose, string token, UserManager<JoinIdentityUser> manager, JoinIdentityUser user) => Task.FromResult(token == Token);

        public Task<bool> CanGenerateTwoFactorTokenAsync(UserManager<JoinIdentityUser> manager, JoinIdentityUser user) => Task.FromResult(false);
    }

    /// <summary>Ссылка вида Portal; параметры собираются через <c>&amp;</c> без HTML-кодирования.</summary>
    private sealed class FakeLinkBuilder : IEmailConfirmationLinkBuilder
    {
        private const string Prefix = "https://portal.test/Account/ConfirmEmail?";

        public string BuildConfirmEmailLink(UserIdentification userId, string code, string? returnUrl)
        {
            var url = $"{Prefix}userId={userId.Value}&code={code}";
            return returnUrl is null ? url : $"{url}&returnUrl={Uri.EscapeDataString(returnUrl)}";
        }

        public static (UserIdentification UserId, string Code, string? ReturnUrl) Parse(string url)
        {
            url.ShouldStartWith(Prefix);
            var query = QueryHelpers.ParseQuery(url[Prefix.Length..]);
            return (
                new UserIdentification(int.Parse(query["userId"].ToString())),
                query["code"].ToString(),
                query.TryGetValue("returnUrl", out var returnUrl) ? returnUrl.ToString() : null);
        }
    }

    private sealed class FakeUserStore : IUserPasswordStore<JoinIdentityUser>, IUserEmailStore<JoinIdentityUser>, IUserSecurityStampStore<JoinIdentityUser>
    {
        public JoinIdentityUser ExistingUser { get; } = new JoinIdentityUser() { UserName = ExistingEmail, Id = 42 };

        public List<JoinIdentityUser> CreatedUsers { get; } = [];

        public JoinUserManager UserManager { get; set; } = null!;

        private readonly Dictionary<int, string> securityStamps = [];

        private int nextCreatedUserId = 100;

        private IEnumerable<JoinIdentityUser> AllUsers => CreatedUsers.Append(ExistingUser);

        public Task<IdentityResult> CreateAsync(JoinIdentityUser user, CancellationToken ct)
        {
            user.Id = nextCreatedUserId++;
            CreatedUsers.Add(user);
            return Task.FromResult(IdentityResult.Success);
        }

        public Task<JoinIdentityUser?> FindByIdAsync(string userId, CancellationToken ct)
            => Task.FromResult(AllUsers.FirstOrDefault(u => u.Id.ToString() == userId));

        // Как в БД: сравнение с нормализованным именем, без Trim
        public Task<JoinIdentityUser?> FindByNameAsync(string normalizedUserName, CancellationToken ct)
            => Task.FromResult(AllUsers.FirstOrDefault(u => string.Equals(u.UserName, normalizedUserName, StringComparison.OrdinalIgnoreCase)));

        public Task<JoinIdentityUser?> FindByEmailAsync(string normalizedEmail, CancellationToken ct) => FindByNameAsync(normalizedEmail, ct);

        public Task SetPasswordHashAsync(JoinIdentityUser user, string? passwordHash, CancellationToken ct)
        {
            user.PasswordHash = passwordHash;
            return Task.CompletedTask;
        }

        public Task<string?> GetPasswordHashAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult(user.PasswordHash);

        public Task<bool> HasPasswordAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult(user.PasswordHash is not null);

        public Task<string?> GetEmailAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult<string?>(user.UserName);

        public Task SetEmailAsync(JoinIdentityUser user, string? email, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> GetEmailConfirmedAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult(user.EmaiLConfirmed);

        public Task SetEmailConfirmedAsync(JoinIdentityUser user, bool confirmed, CancellationToken ct)
        {
            user.EmaiLConfirmed = confirmed;
            return Task.CompletedTask;
        }

        public Task<string?> GetNormalizedEmailAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult<string?>(user.UserName.ToUpperInvariant());

        public Task SetNormalizedEmailAsync(JoinIdentityUser user, string? normalizedEmail, CancellationToken ct) => Task.CompletedTask;

        public Task<string?> GetSecurityStampAsync(JoinIdentityUser user, CancellationToken ct)
            => Task.FromResult<string?>(securityStamps.GetValueOrDefault(user.Id, "security-stamp"));

        public Task SetSecurityStampAsync(JoinIdentityUser user, string? stamp, CancellationToken ct)
        {
            securityStamps[user.Id] = stamp ?? throw new ArgumentNullException(nameof(stamp));
            return Task.CompletedTask;
        }

        public Task<IdentityResult> UpdateAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult(IdentityResult.Success);

        public Task<string> GetUserIdAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult(user.Id.ToString());

        public Task<string?> GetUserNameAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult<string?>(user.UserName);

        public Task<string?> GetNormalizedUserNameAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult<string?>(user.UserName.ToUpperInvariant());

        public Task SetUserNameAsync(JoinIdentityUser user, string? userName, CancellationToken ct) => Task.CompletedTask;

        public Task SetNormalizedUserNameAsync(JoinIdentityUser user, string? normalizedName, CancellationToken ct) => Task.CompletedTask;

        public Task<IdentityResult> DeleteAsync(JoinIdentityUser user, CancellationToken ct) => throw new NotSupportedException();

        public void Dispose() { }
    }
}
