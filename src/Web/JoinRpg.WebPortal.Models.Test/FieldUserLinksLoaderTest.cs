using JoinRpg.DataModel.Extensions;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.WebPortal.Models.Test;

public class FieldUserLinksLoaderTest
{
    /// <summary>
    /// Неутверждённая заявка не видит непубличных полей персонажа, поэтому и пользователей из них
    /// загружать не должна.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UsersFromHiddenCharacterFieldsAreLoadedOnlyForApprovedClaim(bool approved)
    {
        var mock = new MockedProject();
        var hiddenField = mock.CreateField(
            "Скрытая ссылка",
            ProjectFieldVisibility.MasterOnly,
            fieldType: ProjectFieldType.UserLink);
        mock.AssignFieldValues(mock.Character, new FieldWithValue(hiddenField, mock.Master.UserId.ToString()));
        var claim = approved
            ? mock.CreateApprovedClaim(mock.Character, mock.Player)
            : mock.CreateClaim(mock.Character, mock.Player);
        var claimInfo = new ClaimInfo(
            new ClaimInCharacter(mock.GetCharacterInfo(mock.Character), claim.GetId()),
            mock.PlayerInfo);

        var users = await new FakeUserRepository(mock).LoadFieldUserLinks(claimInfo);

        UserIdentification[] expected = approved ? [new UserIdentification(mock.Master.UserId)] : [];
        users.Keys.ShouldBe(expected);
    }
}
