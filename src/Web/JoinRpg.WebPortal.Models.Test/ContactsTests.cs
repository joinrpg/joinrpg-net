using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.Web.Models.Helpers;

namespace JoinRpg.WebPortal.Models.Test;

public class ContactsTests
{
    [Fact]
    public void TestContact()
    {
        var player = new PlayerContactsEntry(
            new UserDisplayName("Player", null),
            Email: "player@joinrpg.ru",
            Vk: "player1",
            Telegram: "player1");
        JoinrpgMarkdownLinkRenderer.GetPlayerContacts(player).ShouldBe(
            "Player (Email: <a href=\"mailto:player@joinrpg.ru\">player@joinrpg.ru</a>, ВК: <a href=\"https://vk.com/player1\">vk.com/player1</a>, "
            + "Телеграм: <a href=\"https://t.me/player1\">t.me/player1</a>)");
    }
}
