using JoinRpg.DataModel;
using JoinRpg.WebPortal.Managers.About;
using JoinRpg.WebPortal.Managers.Test.CharacterGroups;

namespace JoinRpg.WebPortal.Managers.Test.About;

public class AboutTeamManagerTest
{
    [Fact]
    public async Task LoadTeam_TakesNamesFromProfiles_SkipsMissing_KeepsOrder()
    {
        // Порядок в «базе» обратный порядку на странице
        var repository = FakeUserRepository.WithUsers(
            User(17550, "⌗Второй").GetUserInfo(),
            User(77075, "Первый").GetUserInfo());

        var team = await new AboutTeamManager(repository).LoadTeam();

        team.Select(member => (member.User.UserId?.Value, member.User.DisplayName))
            .ShouldBe([(77075, "Первый"), (17550, "⌗Второй")]);
        repository.CallCount.ShouldBe(1);
    }

    private static User User(int id, string name) => new()
    {
        UserId = id,
        PrefferedName = name,
        Email = "user@example.com",
        Auth = new UserAuthDetails(),
        Claims = [],
    };
}
