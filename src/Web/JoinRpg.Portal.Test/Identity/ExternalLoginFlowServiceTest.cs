using System.Security.Claims;
using Joinrpg.Web.Identity;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Services.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Claim = System.Security.Claims.Claim;

namespace JoinRpg.Portal.Test.Identity;

/// <summary>
/// Единый сценарий входа через внешний логин (VK), перенесённый из <c>AccountController</c> (#vk-login-unify).
/// </summary>
public class ExternalLoginFlowServiceTest
{
    private const string VkId = "123456789";

    [Fact]
    public async Task LoginInfoNull_ReturnsFailed()
    {
        var (service, signInManager, _, _, _) = Create();
        signInManager.ExternalLoginInfo = null;

        var result = await service.HandleExternalLoginCallbackAsync(returnUrl: "/projects", CancellationToken.None);

        result.ShouldBe(new ExternalLoginFlowResult.Failed());
    }

    [Fact]
    public async Task LinkedLogin_ReturnsSignedIn_AndExtractsProfile()
    {
        var (service, signInManager, _, userService, store) = Create();
        signInManager.ExternalLoginInfo = CreateLoginInfo(UserExternalLogin.VkProvider, key: VkId, email: null, withVkId: true);
        signInManager.ExternalLoginSignInResults.Clear();
        signInManager.ExternalLoginSignInResults.Add(SignInResult.Success);
        store.Logins.Add(new UserLoginInfo(UserExternalLogin.VkProvider, VkId, UserExternalLogin.VkProvider));

        var result = await service.HandleExternalLoginCallbackAsync(returnUrl: null, CancellationToken.None);

        var signedIn = result.ShouldBeOfType<ExternalLoginFlowResult.SignedIn>();
        signedIn.User.ShouldBe(store.User);
        userService.SetName.ShouldNotBeNull();
        userService.SetVk.ShouldBe(new VkSocialLink(long.Parse(VkId), isVerified: true));
    }

    [Fact]
    public async Task UnknownLogin_WithoutEmail_ReturnsConfirmationRequired()
    {
        var (service, signInManager, _, _, _) = Create();
        signInManager.ExternalLoginInfo = CreateLoginInfo(UserExternalLogin.VkProvider, key: "555", email: null, withVkId: false);

        var result = await service.HandleExternalLoginCallbackAsync(returnUrl: "/characters/1", CancellationToken.None);

        var confirmation = result.ShouldBeOfType<ExternalLoginFlowResult.ConfirmationRequired>();
        confirmation.LoginProviderName.ShouldBe(UserExternalLogin.VkProvider);
        confirmation.ReturnUrl.ShouldBe("/characters/1");
    }

    [Fact]
    public async Task UnknownLogin_WithEmailOfUnconfirmedUser_AutoConfirmsAutoLinks_SignsIn()
    {
        var (service, signInManager, _, _, store) = Create();
        const string providerKey = "987654321";
        signInManager.ExternalLoginInfo = CreateLoginInfo(UserExternalLogin.VkProvider, providerKey, email: FakeLoginStore.UserEmail, withVkId: true);
        store.User.EmaiLConfirmed.ShouldBeFalse();
        // Первый вызов (до привязки) — Failed, повторный после привязки — Success.
        signInManager.ExternalLoginSignInResults.Add(SignInResult.Success);

        var result = await service.HandleExternalLoginCallbackAsync(returnUrl: null, CancellationToken.None);

        var signedIn = result.ShouldBeOfType<ExternalLoginFlowResult.SignedIn>();
        signedIn.User.ShouldBe(store.User);
        store.User.EmaiLConfirmed.ShouldBeTrue();
        store.Logins.Select(l => (l.LoginProvider, l.ProviderKey)).ShouldBe([(UserExternalLogin.VkProvider, providerKey)]);
        signInManager.ExternalLoginSignInCalls.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AddLoginAlreadyAssociated_ReturnsAccountConflict()
    {
        var (service, signInManager, userManager, _, _) = Create();
        const string providerKey = "555666777";
        signInManager.ExternalLoginInfo = CreateLoginInfo(UserExternalLogin.VkProvider, providerKey, email: FakeLoginStore.UserEmail, withVkId: false);
        userManager.AddLoginResult = IdentityResult.Failed(new IdentityError { Code = "LoginAlreadyAssociated" });

        var result = await service.HandleExternalLoginCallbackAsync(returnUrl: null, CancellationToken.None);

        var conflict = result.ShouldBeOfType<ExternalLoginFlowResult.AccountConflict>();
        conflict.LoginProviderDisplayName.ShouldBe(UserExternalLogin.VkProvider);
        conflict.Email.ShouldBe(FakeLoginStore.UserEmail);
    }

    [Fact]
    public async Task ExternalLoginLockedOut_ReturnsLockedOut()
    {
        var (service, signInManager, _, _, store) = Create();
        const string providerKey = "111222333";
        signInManager.ExternalLoginInfo = CreateLoginInfo(UserExternalLogin.VkProvider, providerKey, email: null, withVkId: false);
        signInManager.ExternalLoginSignInResults.Clear();
        signInManager.ExternalLoginSignInResults.Add(SignInResult.LockedOut);
        store.Logins.Add(new UserLoginInfo(UserExternalLogin.VkProvider, providerKey, UserExternalLogin.VkProvider));

        var result = await service.HandleExternalLoginCallbackAsync(returnUrl: null, CancellationToken.None);

        result.ShouldBe(new ExternalLoginFlowResult.LockedOut());
    }

    [Fact]
    public async Task Confirm_LoginInfoMissing_ReturnsExternalLoginMissing()
    {
        var (service, signInManager, _, _, _) = Create();
        signInManager.ExternalLoginInfo = null;

        var result = await service.ConfirmExternalLoginAsync(returnUrl: null, CancellationToken.None);

        result.ShouldBe(new ExternalLoginConfirmationResult.ExternalLoginMissing());
    }

    [Fact]
    public async Task Confirm_EmailClaimMissing_ReturnsEmailMissing()
    {
        var (service, signInManager, _, _, _) = Create();
        signInManager.ExternalLoginInfo = CreateLoginInfo(UserExternalLogin.VkProvider, key: "42", email: null, withVkId: false);

        var result = await service.ConfirmExternalLoginAsync(returnUrl: null, CancellationToken.None);

        result.ShouldBe(new ExternalLoginConfirmationResult.EmailMissing());
    }

    [Fact]
    public async Task Confirm_HappyPath_CreatesUser_AddsLogin_ConfirmsEmail_SignsIn()
    {
        var (service, signInManager, _, userService, store) = Create();
        const string email = "new-player@example.com";
        signInManager.ExternalLoginInfo = CreateLoginInfo(UserExternalLogin.VkProvider, key: "777", email: email, withVkId: true);

        var result = await service.ConfirmExternalLoginAsync(returnUrl: "/home", CancellationToken.None);

        var signedIn = result.ShouldBeOfType<ExternalLoginConfirmationResult.SignedIn>();
        store.CreatedUsers.Count.ShouldBe(1);
        signedIn.User.ShouldBe(store.CreatedUsers[0]);
        store.CreatedUsers[0].EmaiLConfirmed.ShouldBeTrue();
        store.Logins.Select(l => (l.LoginProvider, l.ProviderKey)).ShouldBe([(UserExternalLogin.VkProvider, "777")]);
        signInManager.SignedInUser.ShouldBe(store.CreatedUsers[0]);
        userService.SetName.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("user.@example.com", "example.com", true)]
    [InlineData("player@localhost", "localhost", true)]
    [InlineData("player", null, false)]
    public async Task Confirm_NotWellFormedEmail_LogsWarningWithoutAddress_AndCreatesUser(string email, string? expectedDomain, bool expectedHasAt)
    {
        var logger = new CapturingLogger();
        var (service, signInManager, _, _, store) = Create(logger);
        signInManager.ExternalLoginInfo = CreateLoginInfo(UserExternalLogin.VkProvider, key: "777", email: email, withVkId: true);

        var result = await service.ConfirmExternalLoginAsync(returnUrl: null, CancellationToken.None);

        _ = result.ShouldBeOfType<ExternalLoginConfirmationResult.SignedIn>();
        store.CreatedUsers.Single().UserName.ShouldBe(email);
        var warning = logger.Entries.ShouldHaveSingleItem();
        AssertNotWellFormedWarning(warning, email, expectedDomain, expectedHasAt, expectedOuterWhitespace: false);
    }

    [Fact]
    public async Task Confirm_EmailWithOuterWhitespace_LogsWarning_UserValidatorStillRejects()
    {
        // Пробел не входит в AllowedUserNameCharacters: стандартный UserValidator, как и в проде, отвергает такой UserName.
        const string email = " player2@example.com";
        var logger = new CapturingLogger();
        var (service, signInManager, _, _, store) = Create(logger);
        signInManager.ExternalLoginInfo = CreateLoginInfo(UserExternalLogin.VkProvider, key: "777", email: email, withVkId: true);

        var result = await service.ConfirmExternalLoginAsync(returnUrl: null, CancellationToken.None);

        _ = result.ShouldBeOfType<ExternalLoginConfirmationResult.IdentityFailed>();
        store.CreatedUsers.ShouldBeEmpty();
        var warning = logger.Entries.ShouldHaveSingleItem();
        AssertNotWellFormedWarning(warning, email, "example.com", expectedHasAt: true, expectedOuterWhitespace: true);
    }

    private static void AssertNotWellFormedWarning(LogEntry warning, string email, string? expectedDomain, bool expectedHasAt, bool expectedOuterWhitespace)
    {
        warning.Level.ShouldBe(LogLevel.Warning);
        warning.State["loginProvider"].ShouldBe(UserExternalLogin.VkProvider);
        warning.State["emailDomain"].ShouldBe(expectedDomain);
        warning.State["emailHasAt"].ShouldBe(expectedHasAt);
        warning.State["emailHasOuterWhitespace"].ShouldBe(expectedOuterWhitespace);
        // Локальная часть адреса не должна попасть ни в текст, ни в структурные поля.
        var localPart = email.Trim().Split('@')[0];
        warning.Message.ShouldNotContain(localPart);
        warning.State.Values.Select(v => Convert.ToString(v) ?? "").ShouldAllBe(v => !v.Contains(localPart));
    }

    [Fact]
    public async Task Confirm_WellFormedEmail_DoesNotLogWarning()
    {
        var logger = new CapturingLogger();
        var (service, signInManager, _, _, _) = Create(logger);
        signInManager.ExternalLoginInfo = CreateLoginInfo(UserExternalLogin.VkProvider, key: "777", email: "new-player@example.com", withVkId: true);

        _ = await service.ConfirmExternalLoginAsync(returnUrl: null, CancellationToken.None);

        logger.Entries.ShouldNotContain(e => e.Level >= LogLevel.Warning);
    }

    private static (ExternalLoginFlowService Service, FakeJoinSignInManager SignInManager, FakeJoinUserManager UserManager, FakeUserService UserService, FakeLoginStore Store) Create(
        ILogger<ExternalLoginFlowService>? logger = null)
    {
        var store = new FakeLoginStore();
        var userManager = new FakeJoinUserManager(store, new StubServiceProvider(), Options.Create(CreateIdentityOptions()));
        var signInManager = new FakeJoinSignInManager(userManager, Options.Create(new IdentityOptions()), Options.Create(new AuthenticationOptions()));
        var userService = new FakeUserService();
        var extractor = new ExternalLoginProfileExtractor(userService, userManager, NullLogger<ExternalLoginProfileExtractor>.Instance);
        var service = new ExternalLoginFlowService(signInManager, userManager, extractor, logger ?? NullLogger<ExternalLoginFlowService>.Instance);
        return (service, signInManager, userManager, userService, store);
    }

    private static IdentityOptions CreateIdentityOptions()
    {
        var options = new IdentityOptions();
        // В проде AddDefaultTokenProviders() регистрирует провайдеры токенов в ProviderMap под именем "Default";
        // наш стаб IServiceProvider отдаёт EmailTokenProvider, поэтому регистрируем его явно.
        options.Tokens.EmailConfirmationTokenProvider = "Email";
        options.Tokens.ProviderMap.Add("Email", new TokenProviderDescriptor(typeof(EmailTokenProvider<JoinIdentityUser>)));
        return options;
    }

    private static ExternalLoginInfo CreateLoginInfo(string provider, string key, string? email, bool withVkId)
    {
        var claims = new List<Claim>
        {
            // У VK провайдера числовой id пользователя приходит и в ProviderKey, и в NameIdentifier.
            new(ClaimTypes.NameIdentifier, withVkId ? VkId : key),
            new(ClaimTypes.Name, "Тестовый Игрок"),
        };
        if (email is not null)
        {
            claims.Add(new Claim(ClaimTypes.Email, email));
        }

        return new ExternalLoginInfo(
            new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: provider)),
            loginProvider: provider,
            providerKey: key,
            displayName: provider);
    }

    private sealed record LogEntry(LogLevel Level, string Message, IReadOnlyDictionary<string, object?> State);

    /// <summary>Запоминает уровень, текст и структурные поля записей лога.</summary>
    private sealed class CapturingLogger : ILogger<ExternalLoginFlowService>
    {
        public List<LogEntry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var fields = state as IEnumerable<KeyValuePair<string, object?>> ?? [];
            Entries.Add(new LogEntry(logLevel, formatter(state, exception), fields.ToDictionary(kv => kv.Key, kv => kv.Value)));
        }
    }

    /// <summary>
    /// Отдаёт <see cref="EmailTokenProvider{JoinIdentityUser}"/> при запросе из <c>TokenOptions.ProviderMap</c>:
    /// без этого <c>GenerateEmailConfirmationTokenAsync</c> падает («No token provider registered»).
    /// </summary>
    private sealed class StubServiceProvider : IServiceProvider
    {
        private readonly EmailTokenProvider<JoinIdentityUser> emailTokenProvider = new();

        public object? GetService(Type serviceType)
            => serviceType == typeof(EmailTokenProvider<JoinIdentityUser>) ? emailTokenProvider : null;
    }

    private sealed class FakeJoinUserManager : JoinUserManager
    {
        private readonly FakeLoginStore store;

        public FakeJoinUserManager(FakeLoginStore store, StubServiceProvider services, IOptions<IdentityOptions> options)
            : base(store, options, new PasswordHasher<JoinIdentityUser>(), [new UserValidator<JoinIdentityUser>()], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), services, NullLogger<JoinUserManager>.Instance, new CaptureAccountEmailService())
        {
            this.store = store;
        }

        /// <summary>Задаваемый результат привязки логина; null — реальная привязка через стор.</summary>
        public IdentityResult? AddLoginResult { get; set; }

        public override async Task<IdentityResult> AddLoginAsync(JoinIdentityUser user, UserLoginInfo login)
        {
            if (AddLoginResult is { } result)
            {
                return result;
            }
            await store.AddLoginAsync(user, login, CancellationToken.None);
            return IdentityResult.Success;
        }

        public override Task<JoinIdentityUser?> FindByEmailAsync(string email)
            => store.FindByEmailAsync(email, CancellationToken.None);
    }

    private sealed class FakeJoinSignInManager : JoinSignInManager
    {
        public FakeJoinSignInManager(JoinUserManager userManager, IOptions<IdentityOptions> identityOptions, IOptions<AuthenticationOptions> authenticationOptions)
            : base(
                userManager,
                new HttpContextAccessor { HttpContext = new DefaultHttpContext() },
                new UserClaimsPrincipalFactory<JoinIdentityUser>(userManager, identityOptions),
                identityOptions,
                NullLogger<JoinSignInManager>.Instance,
                new AuthenticationSchemeProvider(authenticationOptions),
                new DefaultUserConfirmation<JoinIdentityUser>(),
                store: null!) // Нам нужен только override SignInAsync, каст в MyUserStore безопасен (null никуда не идёт)
        {
        }

        public ExternalLoginInfo? ExternalLoginInfo { get; set; }

        public List<SignInResult> ExternalLoginSignInResults { get; } = [SignInResult.Failed];

        public List<(string LoginProvider, string ProviderKey, bool IsPersistent)> ExternalLoginSignInCalls { get; } = [];

        public JoinIdentityUser? SignedInUser { get; private set; }

        public override Task<ExternalLoginInfo?> GetExternalLoginInfoAsync(string? expectedXsrf = null)
            => Task.FromResult(ExternalLoginInfo);

        public override Task<SignInResult> ExternalLoginSignInAsync(string loginProvider, string providerKey, bool isPersistent, bool bypassTwoFactor = false)
        {
            ExternalLoginSignInCalls.Add((loginProvider, providerKey, isPersistent));
            // Последний заданный результат повторяется на последующих вызовах.
            var result = ExternalLoginSignInResults[Math.Min(ExternalLoginSignInCalls.Count - 1, ExternalLoginSignInResults.Count - 1)];
            return Task.FromResult(result);
        }

        public override Task SignInAsync(JoinIdentityUser user, bool isPersistent, string? authenticationMethod = null)
        {
            SignedInUser = user;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeLoginStore : IUserLoginStore<JoinIdentityUser>, IUserEmailStore<JoinIdentityUser>, IUserSecurityStampStore<JoinIdentityUser>
    {
        public const string UserEmail = "player@example.com";

        public JoinIdentityUser User { get; } = new JoinIdentityUser() { UserName = UserEmail, Id = 42 };

        public List<UserLoginInfo> Logins { get; } = [];

        public List<JoinIdentityUser> CreatedUsers { get; } = [];

        private string securityStamp = "security-stamp";

        private int nextCreatedUserId = 100;

        public Task AddLoginAsync(JoinIdentityUser user, UserLoginInfo login, CancellationToken ct)
        {
            Logins.Add(login);
            return Task.CompletedTask;
        }

        public Task RemoveLoginAsync(JoinIdentityUser user, string loginProvider, string providerKey, CancellationToken ct)
            => throw new NotSupportedException();

        public Task<IList<UserLoginInfo>> GetLoginsAsync(JoinIdentityUser user, CancellationToken ct)
            => Task.FromResult<IList<UserLoginInfo>>([.. Logins]);

        public Task<JoinIdentityUser?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken ct)
            => Task.FromResult<JoinIdentityUser?>(
                Logins.Any(l => l.LoginProvider == loginProvider && l.ProviderKey == providerKey) ? User : null);

        public Task<JoinIdentityUser?> FindByEmailAsync(string normalizedEmail, CancellationToken ct)
            => Task.FromResult<JoinIdentityUser?>(
                string.Equals(User.UserName, normalizedEmail, StringComparison.OrdinalIgnoreCase) ? User : null);

        public Task<string?> GetEmailAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult<string?>(user.UserName);

        public Task SetEmailAsync(JoinIdentityUser user, string? email, CancellationToken ct)
        {
            user.UserName = email!;
            return Task.CompletedTask;
        }

        public Task<bool> GetEmailConfirmedAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult(user.EmaiLConfirmed);

        public Task SetEmailConfirmedAsync(JoinIdentityUser user, bool confirmed, CancellationToken ct)
        {
            user.EmaiLConfirmed = confirmed;
            return Task.CompletedTask;
        }

        public Task<string?> GetNormalizedEmailAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult<string?>(user.UserName.ToUpperInvariant());

        public Task SetNormalizedEmailAsync(JoinIdentityUser user, string? normalizedEmail, CancellationToken ct) => Task.CompletedTask;

        public Task<string?> GetSecurityStampAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult<string?>(securityStamp);

        public Task SetSecurityStampAsync(JoinIdentityUser user, string? stamp, CancellationToken ct)
        {
            securityStamp = stamp ?? throw new ArgumentNullException(nameof(stamp));
            return Task.CompletedTask;
        }

        public Task<IdentityResult> UpdateAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult(IdentityResult.Success);

        public Task<string> GetUserIdAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult(user.Id.ToString());

        public Task<string?> GetUserNameAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult<string?>(user.UserName);

        public Task<string?> GetNormalizedUserNameAsync(JoinIdentityUser user, CancellationToken ct) => Task.FromResult<string?>(user.UserName.ToUpperInvariant());

        public Task SetUserNameAsync(JoinIdentityUser user, string? userName, CancellationToken ct) => Task.CompletedTask;

        public Task SetNormalizedUserNameAsync(JoinIdentityUser user, string? normalizedName, CancellationToken ct) => Task.CompletedTask;

        public Task<JoinIdentityUser?> FindByIdAsync(string userId, CancellationToken ct)
        {
            var allUsers = CreatedUsers.Append(User);
            return Task.FromResult(allUsers.FirstOrDefault(u => u.Id.ToString() == userId));
        }

        public Task<JoinIdentityUser?> FindByNameAsync(string normalizedUserName, CancellationToken ct)
            => Task.FromResult<JoinIdentityUser?>(
                string.Equals(User.UserName, normalizedUserName, StringComparison.OrdinalIgnoreCase) ? User : null);

        public Task<IdentityResult> CreateAsync(JoinIdentityUser user, CancellationToken ct)
        {
            user.Id = nextCreatedUserId++;
            CreatedUsers.Add(user);
            return Task.FromResult(IdentityResult.Success);
        }

        public Task<IdentityResult> DeleteAsync(JoinIdentityUser user, CancellationToken ct) => throw new NotSupportedException();

        public void Dispose() { }
    }

    private sealed class FakeUserService : IUserService
    {
        public UserFullName? SetName { get; private set; }

        public VkSocialLink? SetVk { get; private set; }

        public DateOnly? BirthDate { get; private set; }

        public Task SetNameIfNotSetWithoutAccessChecks(int userId, UserFullName userFullName)
        {
            SetName = userFullName;
            return Task.CompletedTask;
        }

        public Task SetVkIfNotSetWithoutAccessChecks(int id, VkSocialLink vk, AvatarInfo? avatarInfo, CancellationToken ct = default)
        {
            SetVk = vk;
            return Task.CompletedTask;
        }

        public Task SetBirthDateIfNotSetWithoutAccessChecks(UserIdentification userId, DateOnly birthDate)
        {
            BirthDate = birthDate;
            return Task.CompletedTask;
        }

        public Task UpdateProfile(int userId, UserFullName userFullName, Gender gender, string phoneNumber, string nicknames, string groupNames, string livejournal, ContactsAccessType socialNetworkAccess, string passportData, string registrationAddress, DateOnly? birthDate) => throw new NotSupportedException();

        public Task SetAdminFlag(int userId, bool administratorFlag) => throw new NotSupportedException();

        public Task SetVerificationFlag(int userId, bool verificationFlag) => throw new NotSupportedException();

        public Task RemoveOwnVerification() => throw new NotSupportedException();

        public Task SetBirthDate(UserIdentification userId, DateOnly? birthDate) => throw new NotSupportedException();

        public Task SetTelegramIfNotSetWithoutAccessChecks(int id, TelegramSocialLink telegram, AvatarInfo? avatarInfo, CancellationToken ct = default) => throw new NotSupportedException();

        public Task RemoveVkFromProfile(UserIdentification id) => throw new NotSupportedException();

        public Task RemoveTelegramFromProfile(int id) => throw new NotSupportedException();
    }
}
