using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon.Fields;
using JoinRpg.Web.ProjectMasterTools.Fields;
using JoinRpg.WebPortal.Managers.Fields;

namespace JoinRpg.WebPortal.Managers.Test.Fields;

public class ProjectFieldFormViewModelBuilderTests
{
    private readonly MockedProject _mock = new();

    [Fact]
    public void ToFormViewModel_CopiesFieldSettings()
    {
        var groupId = _mock.Group.CharacterGroupId;
        var field = _mock.AddField(f =>
        {
            f.FieldName = "Навыки";
            f.FieldType = ProjectFieldType.Checkbox;
            f.FieldBoundTo = FieldBoundTo.Claim;
            f.MandatoryStatus = MandatoryStatus.Recommended;
            f.CanPlayerView = true;
            f.CanPlayerEdit = true;
            f.ShowOnUnApprovedClaims = false;
            f.Description = new MarkdownDbValue("Для игрока");
            f.MasterDescription = new MarkdownDbValue("Для мастеров");
            f.AvailableForCharacterGroupIds = [groupId];
            f.IncludeInPrint = false;
            f.Price = 150;
            f.ProgrammaticValue = "skills";
            f.IsActive = false;
        });

        var model = field.ToFormViewModel();

        model.IsCreating.ShouldBeFalse();
        model.FieldId.ShouldBe(field.Id);
        model.ProjectId.ShouldBe(field.Id.ProjectId);
        model.Name.ShouldBe("Навыки");
        model.FieldViewType.ShouldBe(ProjectFieldViewType.Checkbox);
        model.FieldBoundTo.ShouldBe(FieldBoundToViewModel.Claim);
        model.MandatoryStatus.ShouldBe(MandatoryStatusViewType.Recommended);
        model.Visibility.ShouldBe(FieldVisibilityViewModel.PlayerAndMaster);
        model.CanPlayerEdit.ShouldBeTrue();
        model.ShowForUnApprovedClaim.ShouldBeFalse();
        model.DescriptionEditable.ShouldBe("Для игрока");
        model.MasterDescriptionEditable.ShouldBe("Для мастеров");
        model.ShowForGroups.ShouldBe([new CharacterGroupIdentification(field.Id.ProjectId, groupId)]);
        model.IncludeInPrint.ShouldBeFalse();
        model.Price.ShouldBe(150);
        model.ProgrammaticValue.ShouldBe("skills");
        model.IsActive.ShouldBeFalse();
        model.IsNameField.ShouldBeFalse();
        model.HasPricedVariants.ShouldBeFalse();
    }

    [Theory]
    [InlineData(false, false, FieldVisibilityViewModel.MasterOnly)]
    [InlineData(false, true, FieldVisibilityViewModel.PlayerAndMaster)]
    [InlineData(true, true, FieldVisibilityViewModel.Public)]
    public void ToFormViewModel_Visibility(bool isPublic, bool canPlayerView, FieldVisibilityViewModel expected)
    {
        var field = _mock.AddField(f =>
        {
            f.IsPublic = isPublic;
            f.CanPlayerView = canPlayerView;
        });

        field.ToFormViewModel().Visibility.ShouldBe(expected);
    }

    /// <summary>
    /// У поля, которое меняет только мастер, вторая галочка включена, что бы ни хранилось в БД: включив первую,
    /// мастер разрешает игроку менять поле и до принятия заявки.
    /// </summary>
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    public void ToFormViewModel_EditAccessFlags(bool canPlayerEdit, bool showOnUnApprovedClaims, bool expectedShowForUnApprovedClaim)
    {
        var field = _mock.AddField(f =>
        {
            f.CanPlayerView = true;
            f.CanPlayerEdit = canPlayerEdit;
            f.ShowOnUnApprovedClaims = showOnUnApprovedClaims;
        });

        var model = field.ToFormViewModel();

        model.CanPlayerEdit.ShouldBe(canPlayerEdit);
        model.ShowForUnApprovedClaim.ShouldBe(expectedShowForUnApprovedClaim);
    }

    [Fact]
    public void ToFormViewModel_EmptyTextsAreEmptyStrings()
    {
        var field = _mock.AddField(f => f.ProgrammaticValue = null);

        var model = field.ToFormViewModel();

        model.DescriptionEditable.ShouldBe("");
        model.MasterDescriptionEditable.ShouldBe("");
        model.ProgrammaticValue.ShouldBe("");
    }

    [Fact]
    public void ToFormViewModel_NameField_IsMarked()
    {
        var field = _mock.AddField(f =>
        {
            f.IsPublic = true;
            f.CanPlayerView = true;
        });
        _mock.Project.Details.CharacterNameField = _mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field.Id.ProjectFieldId);
        _mock.ReInitProjectInfo();

        _mock.ProjectInfo.GetFieldById(field.Id).ToFormViewModel().IsNameField.ShouldBeTrue();
    }

    /// <summary>
    /// Как правило сервиса о взносе: считается цена любого значения, в том числе неактивного.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ToFormViewModel_PricedVariant_HasPricedVariants(bool variantIsActive)
    {
        var field = AddDropdown(new ProjectFieldDropdownValue { Label = "Платно", Price = 100, IsActive = variantIsActive });

        field.ToFormViewModel().HasPricedVariants.ShouldBeTrue();
    }

    [Fact]
    public void ToFormViewModel_FreeVariants_NoPricedVariants()
    {
        var field = AddDropdown(new ProjectFieldDropdownValue { Label = "Бесплатно", Price = 0, IsActive = true });

        field.ToFormViewModel().HasPricedVariants.ShouldBeFalse();
    }

    private ProjectFieldInfo AddDropdown(ProjectFieldDropdownValue variant)
        => _mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.ValuesOrdering = "";
            variant.ProjectFieldDropdownValueId = 1;
            variant.ProjectId = _mock.Project.ProjectId;
            variant.Project = _mock.Project;
            variant.PlayerSelectable = true;
            f.DropdownValues = [variant];
        });
}
