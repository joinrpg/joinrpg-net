using JoinRpg.Blazor.Client.CommonPages;
using JoinRpg.Common.WebComponents;
using JoinRpg.Data.Interfaces;

namespace JoinRpg.WebPortal.Managers.About;

/// <summary>Команда сайта для страницы /about: состав и роли заданы здесь, имена — из профилей.</summary>
public sealed class AboutTeamManager(IUserRepository userRepository)
{
    private static readonly (UserIdentification UserId, string Role)[] team =
    [
        (new(1), "создатель сайта, программист"), // ЛеоЦарев
        (new(6817), "программист"), // Шико
        (new(393), "документация"), // Атана
        (new(490), "техподдержка"), // Айка
        (new(3173), "тестер"), // Лулукошка
        (new(77075), "DevOps"), // Боромир
        (new(17550), "DevOps"), // Тельнор
    ];

    /// <summary>
    /// Кого нет в базе (локальная, тестовая), того пропускаем: страница должна открываться и там.
    /// </summary>
    public async Task<IReadOnlyCollection<AboutTeamMember>> LoadTeam()
    {
        var users = (await userRepository.GetUserInfoHeaders([.. team.Select(member => member.UserId)]))
            .ToDictionary(user => user.UserId);

        return [.. team
            .Where(member => users.ContainsKey(member.UserId))
            .Select(member => new AboutTeamMember(new UserLinkViewModel(users[member.UserId]), member.Role))];
    }
}
