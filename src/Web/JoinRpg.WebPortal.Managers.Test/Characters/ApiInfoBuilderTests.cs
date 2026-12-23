using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.WebPortal.Managers.Characters;
using JoinRpg.WebPortal.Managers.Test.CharacterGroups;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Test.Characters;

public class ApiInfoBuilderTests
{
    private readonly MockedProject mock = new();

    /// <summary>
    /// Числовой Key привязанного telegram-логина — подтверждённый chat id, на него бот может писать напрямую.
    /// </summary>
    [Fact]
    public void ToPlayerContacts_TelegramLogin_FillsTelegramChatId()
    {
        mock.Player.ExternalLogins.Add(new UserExternalLogin
        {
            Provider = UserExternalLogin.TelegramProvider,
            Key = "12345",
        });

        var contacts = ApiInfoBuilder.ToPlayerContacts(mock.Player.GetUserInfo());

        contacts.TelegramChatId.ShouldBe(12345L);
    }

    /// <summary>
    /// PrettyName из профиля без привязанного логина — неверифицированный контакт: Telegram отдаём как раньше,
    /// но chat id не заполняем.
    /// </summary>
    [Fact]
    public void ToPlayerContacts_TelegramPrettyNameOnly_KeepsTelegramWithoutChatId()
    {
        mock.Player.Extra = new UserExtra { Telegram = "vasya_tg" };

        var contacts = ApiInfoBuilder.ToPlayerContacts(mock.Player.GetUserInfo());

        contacts.Telegram.ShouldBe("vasya_tg");
        contacts.TelegramChatId.ShouldBeNull();
    }

    [Fact]
    public void ToPlayerContacts_NoTelegram_ReturnsNullTelegramChatId()
    {
        var contacts = ApiInfoBuilder.ToPlayerContacts(mock.Player.GetUserInfo());

        contacts.Telegram.ShouldBeNull();
        contacts.TelegramChatId.ShouldBeNull();
    }

    [Fact]
    public void CreatePlayerInfo_ReturnsFullNameParts()
    {
        var info = CreatePlayerInfo(new UserFullName(
            new PrefferedName("Player"), new BornName("Иван"), new SurName("Петров"), new FatherName("Сергеевич")));

        info.SurName.ShouldBe("Петров");
        info.BornName.ShouldBe("Иван");
        info.FatherName.ShouldBe("Сергеевич");
    }

    [Fact]
    public void CreatePlayerInfo_NameNotFilled_ReturnsNulls()
    {
        var info = CreatePlayerInfo(new UserFullName(new PrefferedName("Player"), null, null, null));

        info.SurName.ShouldBeNull();
        info.BornName.ShouldBeNull();
        info.FatherName.ShouldBeNull();
    }

    private CharacterPlayerInfo CreatePlayerInfo(UserFullName fullName)
    {
        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);
        claim.FinanceOperations = [];
        var character = mock.GetCharacterInfo(mock.Character, mock.ProjectInfo);

        return ApiInfoBuilder.CreatePlayerInfo(
            new ClaimInfo(new ClaimInCharacter(character, claim.GetId()), mock.PlayerInfo with { UserFullName = fullName }));
    }
}
