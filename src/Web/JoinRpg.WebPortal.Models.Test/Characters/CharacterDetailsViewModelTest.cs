using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.Markdown;
using JoinRpg.Web.Models.Characters;
using JoinRpg.Web.ProjectCommon;

namespace JoinRpg.WebPortal.Models.Test.Characters;

/// <summary>
/// Страница персонажа без игрока показывает его статус: раньше и у NPC, и у шаблона
/// было написано «Игрок: нет».
/// </summary>
public class CharacterDetailsViewModelTest
{
    private MockedProject Mock { get; } = new MockedProject();

    private CharacterDetailsViewModel CreateViewModel(Character character)
        => new(
            new FakeCurrentUserAccessor(new UserIdentification(Mock.Master.UserId)),
            character,
            Mock.GetCharacterInfo(character),
            plots: [],
            DoNothingLinkRenderer.Instance,
            Mock.ProjectInfo,
            FieldUserLinksLoader.None,
            marks: null);

    [Fact]
    public void NpcIsShownAsNpc()
    {
        Mock.Character.CharacterType = CharacterType.NonPlayer;

        var viewModel = CreateViewModel(Mock.Character);

        viewModel.PlayerLink.ShouldBeNull();
        viewModel.BusyStatus.ShouldBe(CharacterBusyStatusView.Npc);
    }

    [Fact]
    public void SlotIsShownWithLimit()
    {
        var viewModel = CreateViewModel(Mock.CreateSlot("Шаблон", slotLimit: 5));

        viewModel.PlayerLink.ShouldBeNull();
        viewModel.BusyStatus.ShouldBe(CharacterBusyStatusView.Slot);
        viewModel.SlotCount.ShouldBe(5);
    }

    [Fact]
    public void ApprovedPlayerIsShownAsLink()
    {
        _ = Mock.CreateApprovedClaim(Mock.Character, Mock.Player);

        CreateViewModel(Mock.Character).PlayerLink!.UserId.ShouldBe(new UserIdentification(Mock.Player.UserId));
    }
}
