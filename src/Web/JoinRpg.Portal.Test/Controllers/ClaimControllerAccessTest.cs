using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Portal.Controllers;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>Кому открыта страница заявки и действия на ней: игроку заявки и мастерам проекта.</summary>
public class ClaimControllerAccessTest
{
    [Fact]
    public void Player_Allowed() => Check(mock => mock.Player.UserId).ShouldBeTrue();

    [Fact]
    public void Master_Allowed() => Check(mock => mock.Master.UserId).ShouldBeTrue();

    [Fact]
    public void OtherUser_Refused() => Check(mock => mock.Player.UserId + mock.Master.UserId).ShouldBeFalse();

    private static bool Check(Func<MockedProject, int> userId)
    {
        var mock = new MockedProject();
        var claim = mock.CreateClaim(mock.CreateCharacter("Вася"), mock.Player);
        mock.ReInitProjectInfo();

        return ClaimController.IsPlayerOrMaster(claim, new UserIdentification(userId(mock)), mock.ProjectInfo);
    }
}
