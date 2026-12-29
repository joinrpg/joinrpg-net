using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon.Fields;
using JoinRpg.Web.ProjectMasterTools.Fields;
using JoinRpg.WebPortal.Managers.Fields;

namespace JoinRpg.WebPortal.Managers.Test.Fields;

/// <summary>
/// Запросы к сервису полей из формы — как собирала их прежняя MVC-форма (GameFieldController).
/// Аргументы запросов позиционные и во многом одного типа, поэтому флаги и тексты в тестах
/// попарно различаются: перестановка аргументов уронит проверку.
/// </summary>
public class ProjectFieldOperationsViewServiceTests
{
    private static readonly ProjectIdentification ProjectId = new(123);
    private static readonly ProjectFieldIdentification FieldId = new(ProjectId, 7);
    private static readonly CharacterGroupIdentification GroupId = new(ProjectId, 5);

    private static ProjectFieldFormViewModel Creating(
        FieldBoundToViewModel boundTo = FieldBoundToViewModel.Character,
        bool canPlayerView = true)
        => new()
        {
            ProjectId = ProjectId,
            Name = "Имя поля",
            DescriptionEditable = "Описание для игрока",
            MasterDescriptionEditable = "Описание для мастеров",
            FieldViewType = ProjectFieldViewType.Checkbox,
            FieldBoundTo = boundTo,
            MandatoryStatus = MandatoryStatusViewType.Required,
            CanPlayerEdit = true,
            Visibility = canPlayerView ? FieldVisibilityViewModel.PlayerAndMaster : FieldVisibilityViewModel.MasterOnly,
            ShowForUnApprovedClaim = false,
            ValidForNpc = true,
            ShowForGroups = [GroupId],
            // Чего форма создания не показывает, в запрос не попадает
            IncludeInPrint = !canPlayerView,
            Price = 100,
            ProgrammaticValue = "pv",
        };

    private static ProjectFieldFormViewModel Editing()
        => new()
        {
            ProjectId = ProjectId,
            FieldId = FieldId,
            Name = "Имя поля",
            DescriptionEditable = "Описание для игрока",
            MasterDescriptionEditable = "Описание для мастеров",
            // Тип и привязка при правке не меняются и в запрос не идут
            FieldViewType = ProjectFieldViewType.Number,
            FieldBoundTo = FieldBoundToViewModel.Claim,
            MandatoryStatus = MandatoryStatusViewType.Required,
            CanPlayerEdit = true,
            Visibility = FieldVisibilityViewModel.PlayerAndMaster,
            ShowForUnApprovedClaim = false,
            ValidForNpc = true,
            ShowForGroups = [GroupId],
            IncludeInPrint = false,
            Price = 100,
            ProgrammaticValue = "pv",
        };

    [Fact]
    public void CreateRequest_TakesEverySettingFromForm()
    {
        var request = ProjectFieldOperationsViewService.ToCreateRequest(Creating());

        request.ProjectId.ShouldBe(ProjectId);
        request.FieldType.ShouldBe(ProjectFieldType.Checkbox);
        request.FieldBoundTo.ShouldBe(FieldBoundTo.Character);
        request.Name.ShouldBe("Имя поля");
        request.FieldHint.ShouldBe("Описание для игрока");
        request.MasterFieldHint.ShouldBe("Описание для мастеров");
        request.MandatoryStatus.ShouldBe(MandatoryStatus.Required);
        request.EditAccess.ShouldBe(ProjectFieldEditAccess.PlayerAfterApproval);
        request.Visibility.ShouldBe(ProjectFieldVisibility.PlayerAndMaster);
        request.ValidForNpc.ShouldBeTrue();
        request.ShowForGroups.ShouldBe([GroupId]);
        request.IncludeInPrint.ShouldBeTrue();
        request.Price.ShouldBe(0);
        request.ProgrammaticValue.ShouldBeNull();
    }

    [Fact]
    public void CreateRequest_ClaimField()
        => ProjectFieldOperationsViewService.ToCreateRequest(Creating(FieldBoundToViewModel.Claim))
            .FieldBoundTo.ShouldBe(FieldBoundTo.Claim);

    [Theory]
    [InlineData(FieldBoundToViewModel.Character, true, true)]
    [InlineData(FieldBoundToViewModel.Character, false, false)]
    [InlineData(FieldBoundToViewModel.Claim, true, false)]
    public void CreateRequest_IncludeInPrint_ForCharacterFieldVisibleToPlayer(FieldBoundToViewModel boundTo, bool canPlayerView, bool expected)
        => ProjectFieldOperationsViewService.ToCreateRequest(Creating(boundTo, canPlayerView))
            .IncludeInPrint.ShouldBe(expected);

    [Theory]
    [InlineData(FieldVisibilityViewModel.MasterOnly, ProjectFieldVisibility.MasterOnly)]
    [InlineData(FieldVisibilityViewModel.PlayerAndMaster, ProjectFieldVisibility.PlayerAndMaster)]
    [InlineData(FieldVisibilityViewModel.Public, ProjectFieldVisibility.Public)]
    public void Visibility_GoesToRequests(FieldVisibilityViewModel visibility, ProjectFieldVisibility expected)
    {
        var editing = Editing();
        editing.Visibility = visibility;
        var creating = Creating();
        creating.Visibility = visibility;

        ProjectFieldOperationsViewService.ToUpdateRequest(editing).Visibility.ShouldBe(expected);
        ProjectFieldOperationsViewService.ToCreateRequest(creating).Visibility.ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, true, ProjectFieldEditAccess.Player)]
    [InlineData(true, false, ProjectFieldEditAccess.PlayerAfterApproval)]
    [InlineData(false, true, ProjectFieldEditAccess.MasterOnly)]
    [InlineData(false, false, ProjectFieldEditAccess.MasterOnly)]
    public void EditAccess_GoesToRequests(bool canPlayerEdit, bool showForUnApprovedClaim, ProjectFieldEditAccess expected)
    {
        var editing = Editing();
        editing.CanPlayerEdit = canPlayerEdit;
        editing.ShowForUnApprovedClaim = showForUnApprovedClaim;
        var creating = Creating();
        creating.CanPlayerEdit = canPlayerEdit;
        creating.ShowForUnApprovedClaim = showForUnApprovedClaim;

        ProjectFieldOperationsViewService.ToUpdateRequest(editing).EditAccess.ShouldBe(expected);
        ProjectFieldOperationsViewService.ToCreateRequest(creating).EditAccess.ShouldBe(expected);
    }

    [Fact]
    public void CreateRequest_FromEditForm_Throws()
        => Should.Throw<ArgumentException>(() => ProjectFieldOperationsViewService.ToCreateRequest(Editing()));

    [Fact]
    public void UpdateRequest_TakesEverySettingFromForm()
    {
        var request = ProjectFieldOperationsViewService.ToUpdateRequest(Editing());

        request.ProjectFieldId.ShouldBe(FieldId);
        request.ProjectId.ShouldBe(ProjectId);
        request.Name.ShouldBe("Имя поля");
        request.FieldHint.ShouldBe("Описание для игрока");
        request.MasterFieldHint.ShouldBe("Описание для мастеров");
        request.MandatoryStatus.ShouldBe(MandatoryStatus.Required);
        request.EditAccess.ShouldBe(ProjectFieldEditAccess.PlayerAfterApproval);
        request.Visibility.ShouldBe(ProjectFieldVisibility.PlayerAndMaster);
        request.ValidForNpc.ShouldBeTrue();
        request.ShowForGroups.ShouldBe([GroupId]);
        request.IncludeInPrint.ShouldBeFalse();
        request.Price.ShouldBe(100);
        request.ProgrammaticValue.ShouldBe("pv");
    }

    [Fact]
    public void UpdateRequest_FromCreateForm_Throws()
        => Should.Throw<ArgumentException>(() => ProjectFieldOperationsViewService.ToUpdateRequest(Creating()));

    /// <summary>
    /// Запрос в обход формы может прислать <c>"showForGroups": null</c> — это поле без ограничения по группам, а не 500.
    /// </summary>
    [Fact]
    public void Requests_NullShowForGroups_NoGroups()
    {
        var creating = Creating();
        creating.ShowForGroups = null!;
        var editing = Editing();
        editing.ShowForGroups = null!;

        ProjectFieldOperationsViewService.ToCreateRequest(creating).ShowForGroups.ShouldBeEmpty();
        ProjectFieldOperationsViewService.ToUpdateRequest(editing).ShowForGroups.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetFieldForEdit_UnknownField_NotFound()
    {
        var mock = new MockedProject();
        var service = new ProjectFieldOperationsViewService(
            fieldSetupService: null!, // получение формы в сервис полей не ходит
            new FakeProjectMetadataRepository(mock),
            new FakeCurrentUserAccessor(mock.Master.UserId));

        // «Не найдено» общий обработчик превращает в 404; KeyNotFoundException давал 500 (#6504).
        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(
            () => service.GetFieldForEdit(new ProjectFieldIdentification(mock.ProjectInfo.ProjectId, 9999)));
    }
}
