using JoinRpg.DomainTypes.Users;
using JoinRpg.Web.UserProfile;

namespace JoinRpg.WebPortal.Managers.Test.UserProfile;

public class UserLoginInfoViewModelBuilderTests
{
    private static UserInfoExtended BuildUserInfo(
        VkSocialLink? vk = null,
        TelegramSocialLink? telegram = null,
        bool hasPassword = true)
    {
        return new UserInfoExtended(
            UserId: new UserIdentification(1),
            Social: new UserSocialNetworks(telegram, null, null, vk, ContactsAccessType.Public),
            ActiveClaims: [],
            ActiveProjects: [],
            AllProjects: [],
            IsAdmin: false,
            SelectedAvatar: null,
            Email: new Email("player@example.com"),
            EmailConfirmed: true,
            UserFullName: new UserFullName(new PrefferedName("Player"), null, null, null),
            VerifiedProfileFlag: false,
            PhoneNumber: null,
            HasPassword: hasPassword);
    }

    [Fact]
    public void GetSocialLogins_NoProfileNoLogin_AllowsLink()
    {
        var user = BuildUserInfo();

        var vk = user.GetSocialLogins().Single(x => x.LoginProvider == ProviderDescViewModel.Vk);

        vk.AllowLink.ShouldBeTrue();
        vk.AllowUnlink.ShouldBeFalse();
        vk.NeedToReLink.ShouldBeFalse();
    }

    [Fact]
    public void GetSocialLogins_LinkedWithOtherLoginMethod_AllowsUnlinkAndNotOnlyMethod()
    {
        var user = BuildUserInfo(vk: new VkSocialLink(123, isVerified: true), hasPassword: true);

        var vk = user.GetSocialLogins().Single(x => x.LoginProvider == ProviderDescViewModel.Vk);

        vk.AllowLink.ShouldBeFalse();
        vk.AllowUnlink.ShouldBeTrue();
        vk.NeedToReLink.ShouldBeFalse();
        vk.IsOnlyLoginMethod.ShouldBeFalse();
    }

    [Fact]
    public void GetSocialLogins_LinkedWithNoOtherLoginMethod_IsOnlyLoginMethod()
    {
        var user = BuildUserInfo(vk: new VkSocialLink(123, isVerified: true), hasPassword: false);

        var vk = user.GetSocialLogins().Single(x => x.LoginProvider == ProviderDescViewModel.Vk);

        vk.IsOnlyLoginMethod.ShouldBeTrue();
    }

    [Fact]
    public void GetSocialLogins_ProfileValuePresentButNotVerified_NeedsRelinkButCanBeUnlinked()
    {
        // Непровереннный VK можно отвязать, не подтверждая — не только предложить повторную привязку.
        var user = BuildUserInfo(vk: new VkSocialLink(123, isVerified: false));

        var vk = user.GetSocialLogins().Single(x => x.LoginProvider == ProviderDescViewModel.Vk);

        vk.AllowLink.ShouldBeFalse();
        vk.AllowUnlink.ShouldBeTrue();
        vk.NeedToReLink.ShouldBeTrue();
    }

    [Fact]
    public void GetSocialLogins_LegacyProfileValueWithoutExternalLogin_NeedsRelinkButCanBeUnlinked()
    {
        // Только legacy-поле (PrettyName без числового Id) — ExternalLogin отсутствует, но
        // сам legacy-контакт всё равно можно удалить.
        var user = BuildUserInfo(vk: new VkSocialLink(null, new PrefferedName("durov")));

        var vk = user.GetSocialLogins().Single(x => x.LoginProvider == ProviderDescViewModel.Vk);

        vk.AllowLink.ShouldBeFalse();
        vk.AllowUnlink.ShouldBeTrue();
        vk.NeedToReLink.ShouldBeTrue();
    }

    [Fact]
    public void GetSocialLogins_TelegramNeverBlocksUnlinkEvenAsSingleLoginMethod()
    {
        // Vk — единственный настоящий способ входа (CanLogin=true), Telegram привязан
        // дополнительно, но никогда не даёт войти сам по себе — отвязать его можно всегда.
        var user = BuildUserInfo(
            vk: new VkSocialLink(123, isVerified: true),
            telegram: new TelegramSocialLink(new TelegramChatId(456), isVerified: true),
            hasPassword: false);

        var telegram = user.GetSocialLogins().Single(x => x.LoginProvider == ProviderDescViewModel.Telegram);

        telegram.AllowUnlink.ShouldBeTrue();
        telegram.IsOnlyLoginMethod.ShouldBeFalse();
    }

    [Fact]
    public void GetSocialLogins_TelegramOnlyConnection_DoesNotCountAsLoginMethod()
    {
        // Telegram привязан, пароля и ВК нет — но т.к. Telegram не умеет логинить,
        // "единственного способа входа" фактически тоже нет.
        var user = BuildUserInfo(
            telegram: new TelegramSocialLink(new TelegramChatId(456), isVerified: true),
            hasPassword: false);

        var telegram = user.GetSocialLogins().Single(x => x.LoginProvider == ProviderDescViewModel.Telegram);

        telegram.AllowUnlink.ShouldBeTrue();
        telegram.IsOnlyLoginMethod.ShouldBeFalse();
    }
}
