using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.DomainTypes.Users;
// В JoinRpg.DataModel есть своя ProjectDetails (EF-сущность), здесь нужна доменная.
using ProjectDetails = JoinRpg.DomainTypes.ProjectMetadata.ProjectDetails;

namespace JoinRpg.WebPortal.Models.Test;

public class AddClaimViewModelTest
{
    private MockedProject Mock { get; } = new MockedProject();

    /// <summary>
    /// Вьюмодель строится поверх агрегата (ADR013), поэтому собирать его надо после всех правок
    /// персонажа и проекта — он привязан к текущему экземпляру <see cref="ProjectInfo"/>.
    /// </summary>
    private AddClaimViewModel CreateViewModel(Character character, UserInfoExtended? userInfo = null)
        => AddClaimViewModel.Create(
            Mock.GetCharacterInfo(character),
            userInfo ?? Mock.PlayerInfo,
            CreateProjectDetails(),
            FieldUserLinksLoader.None);

    private ProjectDetails CreateProjectDetails()
        => new(Mock.ProjectInfo, new MarkdownString(""), new MarkdownString("правила подачи"), [], false, new MarkdownString(""), []);

    [Fact]
    public void AddClaimAllowedCharacter()
    {
        var vm = CreateViewModel(Mock.Character);
        vm.CanSendClaim().ShouldBeTrue();
    }

    /// <summary>
    /// Правила подачи приходят из <see cref="ProjectDetails"/>, а не из EF-проекта.
    /// </summary>
    [Fact]
    public void ClaimApplyRulesAreShown()
        => CreateViewModel(Mock.Character).ClaimApplyRules.ShouldNotBeNull().ToString().ShouldContain("правила подачи");

    [Fact]
    public void CantSendClaimToInactiveCharacter()
    {
        var inactive = Mock.CreateCharacter("inactive");
        inactive.IsActive = false;
        var vm = CreateViewModel(inactive);
        vm.CanSendClaim().ShouldBeFalse();
    }

    [Fact]
    public void CantSendClaimIfProjectDisabled()
    {
        Mock.Project.IsAcceptingClaims = false;
        // Статус проекта считается из самого проекта, поэтому достаточно перестроить метаданные —
        // агрегат персонажа обязан быть привязан к тому же экземпляру ProjectInfo.
        Mock.ReInitProjectInfo();

        var vm = CreateViewModel(Mock.Character);
        vm.CanSendClaim().ShouldBeFalse();
        vm.IsProjectRelatedReason.ShouldBeTrue();

    }

    /// <summary>
    /// Мастеру форма показывается и при закрытом приёме заявок — это его способ посмотреть, что
    /// увидит игрок, не открывая заявки. Отправить её всё равно нельзя.
    /// </summary>
    [Fact]
    public void MasterSeesFieldsEvenIfClaimsClosed()
    {
        Mock.Project.IsAcceptingClaims = false;
        Mock.ReInitProjectInfo();

        var vm = CreateViewModel(Mock.Character, Mock.MasterInfo);
        vm.HasMasterAccess.ShouldBeTrue();
        vm.ShowFields.ShouldBeTrue();
        vm.CanSendClaim().ShouldBeFalse();
        // Причина фатальная, но вместе с мастерскими правами форму она больше не прячет.
        vm.IsProjectRelatedReason.ShouldBeTrue();
    }

    [Fact]
    public void MasterSeesFieldsEvenIfProjectArchived()
    {
        // Архив — это Active = false вместе с закрытым приёмом заявок, см. ProjectLoaderCommon.CreateStatus.
        Mock.Project.Active = false;
        Mock.Project.IsAcceptingClaims = false;
        Mock.ReInitProjectInfo();

        var vm = CreateViewModel(Mock.Character, Mock.MasterInfo);
        vm.ShowFields.ShouldBeTrue();
        vm.CanSendClaim().ShouldBeFalse();
    }

    /// <summary>
    /// Игроку при закрытом приёме заявок форму по-прежнему не показываем.
    /// </summary>
    [Fact]
    public void PlayerDoesNotSeeFieldsIfClaimsClosed()
    {
        Mock.Project.IsAcceptingClaims = false;
        Mock.ReInitProjectInfo();

        var vm = CreateViewModel(Mock.Character);
        vm.HasMasterAccess.ShouldBeFalse();
        vm.ShowFields.ShouldBeFalse();
    }

    [Fact]
    public void CantSendClaimToNPC()
    {
        Mock.Character.CharacterType = CharacterType.NonPlayer;
        var vm = CreateViewModel(Mock.Character);
        vm.CanSendClaim().ShouldBeFalse();
        vm.IsProjectRelatedReason.ShouldBeFalse();
    }

    [Fact]
    public void CanSendClaimToSlot()
    {
        Mock.Character.CharacterType = CharacterType.Slot;
        Mock.Character.CharacterSlotLimit = null;
        var vm = CreateViewModel(Mock.Character);
        vm.CanSendClaim().ShouldBeTrue();
        vm.IsProjectRelatedReason.ShouldBeFalse();
    }

    [Fact]
    public void CantSendClaimIfNoSlotsChar()
    {
        Mock.Character.CharacterType = CharacterType.Slot;
        Mock.Character.CharacterSlotLimit = 0;
        var vm = CreateViewModel(Mock.Character);
        vm.CanSendClaim().ShouldBeFalse();
        vm.IsProjectRelatedReason.ShouldBeFalse();
    }

    [Fact]
    public void CantSendClaimToSameCharacter()
    {
        _ = Mock.CreateClaim(Mock.Character, Mock.Player);
        var vm = CreateViewModel(Mock.Character);
        vm.CanSendClaim().ShouldBeFalse();
        vm.IsProjectRelatedReason.ShouldBeFalse();
    }

    [Fact]
    public void CantSendClaimToSameCharacterEvenProjectSettingsAllowsMultiple()
    {
        Mock.Project.Details.EnableManyCharacters = true;
        _ = Mock.CreateClaim(Mock.Character, Mock.Player);
        var vm = CreateViewModel(Mock.Character);
        vm.CanSendClaim().ShouldBeFalse();
        vm.IsProjectRelatedReason.ShouldBeFalse();
    }

    [Fact]
    public void PublicFieldsShouldBeShownOnCharacters()
    {
        //var field = Mock.CreateField(new ProjectField() { IsPublic = true, CanPlayerEdit = false });
        var value = new FieldWithValue(Mock.PublicFieldInfo, "xxx");
        Mock.Character.JsonData = new[] { value }.SerializeFields();

        var vm = CreateViewModel(Mock.Character);
        var fieldView = vm.Fields.ShouldNotBeNull().Field(Mock.PublicFieldInfo);
        _ = fieldView.ShouldNotBeNull();
        fieldView.ShouldBeVisible();
        fieldView.ShouldBeReadonly();
        fieldView.Value.ShouldBe("xxx");
    }

    /// <summary>
    /// Сохранение заявки непубличных значений персонажа не видит. Если бы форма их подставляла, игрок увидел бы
    /// чужое, а отправить недоступное ему поле с готовым значением не смог бы.
    /// </summary>
    [Fact]
    public void NonPublicValueOfCharacterIsNotShown()
    {
        var available = Mock.CharacterFieldInfo;
        var unavailable = CreateFieldOfForeignGroup();
        Mock.Character.JsonData = new[]
        {
            new FieldWithValue(available, "xxx"),
            new FieldWithValue(unavailable, "yyy"),
        }.SerializeFields();

        var fields = CreateViewModel(Mock.Character).Fields.ShouldNotBeNull();

        var availableView = fields.Field(available).ShouldNotBeNull();
        availableView.ShouldBeEditable();
        availableView.ShouldNotHaveValue();
        var unavailableView = fields.Field(unavailable).ShouldNotBeNull();
        unavailableView.ShouldBeReadonly();
        unavailableView.ShouldNotHaveValue();
    }

    /// <summary>
    /// После ошибки форма рисуется с присланными значениями, но поля, скрытые от игрока, от этого не появляются.
    /// </summary>
    [Fact]
    public void PostedValueDoesNotRevealUnavailableField()
    {
        var available = Mock.CharacterFieldInfo;
        var unavailable = CreateFieldOfForeignGroup();

        var fields = CreateViewModel(Mock.Character)
            .Fill(
                Mock.GetCharacterInfo(Mock.Character),
                Mock.PlayerInfo,
                CreateProjectDetails(),
                FieldUserLinksLoader.None,
                new Dictionary<int, string?>
                {
                    [available.Id.ProjectFieldId] = "xxx",
                    [unavailable.Id.ProjectFieldId] = "yyy",
                })
            .Fields.ShouldNotBeNull();

        var availableView = fields.Field(available).ShouldNotBeNull();
        availableView.ShouldBeEditable();
        availableView.Value.ShouldBe("xxx");
        var unavailableView = fields.Field(unavailable).ShouldNotBeNull();
        unavailableView.ShouldBeReadonly();
        unavailableView.ShouldBeHidden();
    }

    private ProjectFieldInfo CreateFieldOfForeignGroup()
    {
        var group = Mock.CreateCharacterGroup();
        return Mock.CreateField(
            "Заклинания",
            canPlayerEdit: true,
            showOnUnApprovedClaims: true,
            availForIds: [new(Mock.ProjectInfo.ProjectId, group.CharacterGroupId)]);
    }
}
