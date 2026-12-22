using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.ProjectCommon.CurrentUser;

namespace JoinRpg.Web.ProjectCommon.Test.CurrentUser;

/// <summary>
/// Состояние уезжает с сервера в WASM через PersistentComponentState, то есть через JSON. Если тип перестанет
/// десериализоваться, сервер этого не заметит, а остров получит пустое состояние или не стартует.
/// </summary>
public class CurrentUserStateJsonTest
{
    [Fact]
    public void UserSurvivesJsonRoundTrip()
    {
        var user = new UserInfoHeader(new UserIdentification(4), new UserDisplayName("master", "Мастер Мастеров"), new AvatarIdentification(7));

        RoundTrip(user).ShouldBe(user);
    }

    [Fact]
    public void UserWithoutAvatarSurvivesJsonRoundTrip()
    {
        var user = new UserInfoHeader(new UserIdentification(4), new UserDisplayName("master", null), Avatar: null);

        RoundTrip(user).ShouldBe(user);
    }

    [Fact]
    public void ProjectAccessSurvivesJsonRoundTrip()
    {
        var access = new ProjectAccessDto(new ProjectIdentification(1), [Permission.None, Permission.CanManageMoney]);

        var restored = RoundTrip(access).ShouldNotBeNull();

        restored.ProjectId.ShouldBe(access.ProjectId);
        restored.Permissions.ShouldBe(access.Permissions);
    }

    private static T? RoundTrip<T>(T value)
        => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, JsonSerializerOptions.Web), JsonSerializerOptions.Web);
}
