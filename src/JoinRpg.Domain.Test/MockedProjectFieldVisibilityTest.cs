using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Domain.Test;

/// <summary>
/// Набор комбинаций «видимость поля + право игрока менять», которые <see cref="MockedProject"/>
/// обязан воспроизводить.
/// </summary>
/// <remarks>
/// Прод хранит видимость двумя флагами (<c>ProjectField.IsPublic</c>, <c>CanPlayerView</c>), а право
/// менять — отдельной настройкой <c>EditAccess</c>. <see cref="ProjectFieldVisibility"/> выводится из флагов
/// (<see cref="ProjectFieldVisibilityExtensions.FromFlags"/>; «публичное, но скрыто от игрока» в нём
/// невыразимо). Единственная запрещённая комбинация видимости и права менять — «игрок может менять
/// поле, которого не видит»
/// (<see cref="FieldSettingsRules"/>, <see cref="FieldSettingsViolation.PlayerEditableFieldHiddenFromPlayer"/>;
/// в форме поля — <c>ProjectFieldFormViewModel.Validate</c>). Мок раньше запрещал заодно и «публичное + игрок
/// может менять», из-за чего реальный баг потери значения такого поля в непринятой заявке жил
/// незамеченным.
/// </remarks>
public class MockedProjectFieldVisibilityTest
{
    private readonly MockedProject mock = new();

    [Fact]
    public void PublicFieldCanBeEditableByPlayer()
    {
        var field = mock.CreateField(
            "Публичное, игрок может менять",
            ProjectFieldVisibility.Public,
            editAccess: ProjectFieldEditAccess.Player);

        field.IsPublic.ShouldBeTrue();
        field.CanPlayerEdit.ShouldBeTrue();

        // Публичное поле видно любому зрителю, даже анонимному.
        field.HasViewAccess(AccessArguments.None).ShouldBeTrue();

        // А менять его может игрок со своей (пусть и непринятой) заявкой.
        var claim = mock.CreateClaim(mock.Character, mock.Player);
        var playerAccess = AccessArgumentsFactory.Create(claim, mock.Player.UserId, mock.ProjectInfo);

        field.HasEditAccess(playerAccess).ShouldBeTrue();
    }

    [Fact]
    public void PlayerVisibleFieldCanBeEditableByPlayer()
    {
        var field = mock.CreateField(
            "Видно игроку, игрок может менять",
            ProjectFieldVisibility.PlayerAndMaster,
            editAccess: ProjectFieldEditAccess.Player);

        // Непубличное поле видно только участникам: игроку — с утверждённой заявки.
        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);
        var playerAccess = AccessArgumentsFactory.Create(claim, mock.Player.UserId, mock.ProjectInfo);

        field.HasViewAccess(playerAccess).ShouldBeTrue();
        field.HasEditAccess(playerAccess).ShouldBeTrue();
        field.HasViewAccess(AccessArguments.None).ShouldBeFalse();
    }

    [Fact]
    public void MasterOnlyFieldCantBeEditableByPlayer()
        => Should.Throw<InvalidOperationException>(() => mock.CreateField(
            "Только мастера, но игрок может менять",
            ProjectFieldVisibility.MasterOnly,
            editAccess: ProjectFieldEditAccess.PlayerAfterApproval));
}
