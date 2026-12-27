using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.Domain.Test.Access;

/// <summary>Доступ к заявке по EF-сущности: он есть у игрока заявки и у действующих мастеров проекта.</summary>
public class ClaimAccessTest
{
    private readonly MockedProject mock = new();

    [Fact]
    public void Player_Allowed() => HasAccess(mock.Player.UserId).ShouldBeTrue();

    [Fact]
    public void Master_Allowed() => HasAccess(mock.Master.UserId).ShouldBeTrue();

    [Fact]
    public void OtherUser_Refused() => HasAccess(mock.Player.UserId + mock.Master.UserId).ShouldBeFalse();

    [Fact]
    public void RemovedMaster_Refused()
    {
        var removed = mock.CreateMaster();
        mock.Project.ProjectAcls.Single(acl => acl.UserId == removed.UserId).Status = ProjectAclStatus.Removed;

        HasAccess(removed.UserId).ShouldBeFalse();
    }

    [Fact]
    public void ApprovedPlayerOfSameCharacter_Refused()
    {
        // Персонаж занят другим игроком: доступ к персонажу не открывает чужую заявку на него.
        var approvedPlayerId = mock.Player.UserId + mock.Master.UserId;
        var character = mock.CreateCharacter("Вася");
        _ = mock.CreateApprovedClaim(character, new DataModel.User { UserId = approvedPlayerId, Claims = [] });

        HasAccess(approvedPlayerId, character).ShouldBeFalse();
    }

    private bool HasAccess(int userId, DataModel.Character? character = null)
    {
        var claim = mock.CreateClaim(character ?? mock.CreateCharacter("Вася"), mock.Player);
        mock.ReInitProjectInfo();

        return AccessArgumentsFactory.Create(claim, userId, mock.ProjectInfo).AnyAccessToClaim;
    }
}
