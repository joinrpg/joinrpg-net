using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.WebPortal.Models.Test.Characters;

/// <summary>
/// Поля на странице персонажа: <see cref="CustomFieldsViewModel.ForCharacter"/>.
/// </summary>
public class CharacterFieldsViewModelTest
{
    private MockedProject Mock { get; } = new MockedProject();

    /// <summary>
    /// В отличие от формы подачи заявки, непубличные значения персонажа здесь не вырезаются:
    /// показывать их или нет, решают права смотрящего.
    /// </summary>
    [Fact]
    public void NonPublicFieldIsShownToMasterOnly()
    {
        Mock.AssignFieldValues(Mock.Character, new FieldWithValue(Mock.MasterOnlyFieldInfo, "секрет"));

        var forMaster = CreateViewModel(Mock.Master.UserId).Field(Mock.MasterOnlyFieldInfo).ShouldNotBeNull();
        forMaster.Value.ShouldBe("секрет");
        forMaster.ShouldBeVisible();

        CreateViewModel(Mock.Player.UserId).Field(Mock.MasterOnlyFieldInfo).ShouldNotBeNull().ShouldBeHidden();
    }

    [Fact]
    public void ClaimFieldIsNotIncluded()
    {
        var claimField = AddField(FieldBoundTo.Claim);
        var characterField = AddField(FieldBoundTo.Character);
        var claim = Mock.CreateApprovedClaim(Mock.Character, Mock.Player);
        Mock.AssignFieldValues(claim, new FieldWithValue(claimField, "из заявки"));

        var viewModel = CreateViewModel(Mock.Master.UserId);

        viewModel.Field(claimField).ShouldBeNull();
        _ = viewModel.Field(characterField).ShouldNotBeNull();
    }

    [Fact]
    public void ApprovedClaimValueOverridesCharacterValue()
    {
        var claim = Mock.CreateApprovedClaim(Mock.Character, Mock.Player);
        Mock.AssignFieldValues(Mock.Character, new FieldWithValue(Mock.CharacterFieldInfo, "персонаж"));
        Mock.AssignFieldValues(claim, new FieldWithValue(Mock.CharacterFieldInfo, "заявка"));

        CreateViewModel(Mock.Master.UserId).Field(Mock.CharacterFieldInfo).ShouldNotBeNull().Value.ShouldBe("заявка");
    }

    private ProjectFieldInfo AddField(FieldBoundTo boundTo)
        => Mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.FieldBoundTo = boundTo;
        });

    private CustomFieldsViewModel CreateViewModel(int userId)
    {
        var character = Mock.GetCharacterInfo(Mock.Character);
        return CustomFieldsViewModel.ForCharacter(
            character,
            AccessArgumentsFactory.Create(character, new UserIdentification(userId)),
            FieldUserLinksLoader.None);
    }
}
