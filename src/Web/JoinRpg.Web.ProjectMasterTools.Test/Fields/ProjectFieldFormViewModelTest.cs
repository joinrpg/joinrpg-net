using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon.Fields;
using JoinRpg.Web.ProjectMasterTools.Fields;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.Fields;

/// <summary>
/// Перекрёстные правила формы поля — те же, что были в MVC-формах создания и правки.
/// Окончательно их проверяет сервис; здесь — что форма покажет мастеру до отправки.
/// </summary>
public class ProjectFieldFormViewModelTest
{
    private static readonly ProjectIdentification ProjectId = new(123);
    private static readonly ProjectFieldIdentification FieldId = new(ProjectId, 7);

    private static ProjectFieldFormViewModel Creating() => new() { ProjectId = ProjectId, Name = "Поле", Visibility = FieldVisibilityViewModel.PlayerAndMaster };

    private static ProjectFieldFormViewModel Editing(
        ProjectFieldViewType type = ProjectFieldViewType.String,
        bool isNameField = false,
        bool hasPricedVariants = false)
        => new()
        {
            ProjectId = ProjectId,
            FieldId = FieldId,
            Name = "Поле",
            FieldViewType = type,
            Visibility = isNameField ? FieldVisibilityViewModel.Public : FieldVisibilityViewModel.PlayerAndMaster,
            IsNameField = isNameField,
            HasPricedVariants = hasPricedVariants,
        };

    private static ProjectFieldFormViewModel ForMode(bool creating) => creating ? Creating() : Editing();

    private static List<string?> Validate(ProjectFieldFormViewModel model)
    {
        var results = new List<ValidationResult>();
        _ = Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return [.. results.Select(r => r.ErrorMessage)];
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DefaultsAreValid(bool creating) => Validate(ForMode(creating)).ShouldBeEmpty();

    [Fact]
    public void CreatingByDefault_IsCharacterStringFieldShownOnUnapprovedClaims()
    {
        var model = new ProjectFieldFormViewModel { ProjectId = ProjectId };

        model.IsCreating.ShouldBeTrue();
        model.FieldBoundTo.ShouldBe(FieldBoundToViewModel.Character);
        model.FieldViewType.ShouldBe(ProjectFieldViewType.String);
        model.MandatoryStatus.ShouldBe(MandatoryStatusViewType.Optional);
        model.ShowForUnApprovedClaim.ShouldBeTrue();
    }

    [Fact]
    public void EmptyName_IsRejected()
    {
        var model = Creating();
        model.Name = "";

        Validate(model).ShouldBe(["Укажите название поля"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlayerEditableFieldHiddenFromPlayer_IsRejected(bool creating)
    {
        var model = ForMode(creating);
        model.Visibility = FieldVisibilityViewModel.MasterOnly;
        model.CanPlayerEdit = true;
        model.IncludeInPrint = false;

        Validate(model).ShouldBe(["Нельзя скрыть поле от игрока и одновременно разрешить редактирование поля."]);
    }

    [Theory]
    [InlineData(FieldVisibilityViewModel.MasterOnly, false, false)]
    [InlineData(FieldVisibilityViewModel.PlayerAndMaster, true, false)]
    [InlineData(FieldVisibilityViewModel.Public, true, true)]
    public void Visibility_GivesFlags(FieldVisibilityViewModel visibility, bool canView, bool isPublic)
    {
        var model = Editing();
        model.Visibility = visibility;

        model.CanPlayerView.ShouldBe(canView);
        model.IsPublic.ShouldBe(isPublic);
    }

    [Fact]
    public void PublicPlayerEditableField_IsValid()
    {
        var model = Editing();
        model.Visibility = FieldVisibilityViewModel.Public;
        model.CanPlayerEdit = true;

        Validate(model).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(MandatoryStatusViewType.Recommended)]
    [InlineData(MandatoryStatusViewType.Required)]
    public void MandatoryHeader_IsRejected(MandatoryStatusViewType status)
    {
        var model = Creating();
        model.FieldViewType = ProjectFieldViewType.Header;
        model.MandatoryStatus = status;

        Validate(model).ShouldBe(["Заголовок не может быть обязательным."]);
    }

    [Fact]
    public void MandatoryNonHeader_IsValid()
    {
        var model = Creating();
        model.MandatoryStatus = MandatoryStatusViewType.Required;

        Validate(model).ShouldBeEmpty();
    }

    [Fact]
    public void Creating_ClaimFieldForNpc_IsRejected()
    {
        var model = Creating();
        model.FieldBoundTo = FieldBoundToViewModel.Claim;
        model.ValidForNpc = true;

        Validate(model).ShouldBe(["Невозможно разрешить NPC поля, связанные с заявкой."]);
    }

    [Fact]
    public void Creating_CharacterFieldForNpc_IsValid()
    {
        var model = Creating();
        model.ValidForNpc = true;

        Validate(model).ShouldBeEmpty();
    }

    /// <summary>
    /// Галочку NPC у поля заявки форма правки не показывает — старое значение не должно блокировать сохранение.
    /// </summary>
    [Fact]
    public void Editing_ClaimFieldForNpc_IsNotCheckedByForm()
    {
        var model = Editing();
        model.FieldBoundTo = FieldBoundToViewModel.Claim;
        model.ValidForNpc = true;

        Validate(model).ShouldBeEmpty();
    }

    /// <summary>
    /// При создании галочки «в распечатки» нет — её значение по умолчанию не мешает скрыть поле от игрока.
    /// </summary>
    [Fact]
    public void Creating_HiddenFieldWithDefaultIncludeInPrint_IsValid()
    {
        var model = Creating();
        model.Visibility = FieldVisibilityViewModel.MasterOnly;

        model.IncludeInPrint.ShouldBeTrue();
        Validate(model).ShouldBeEmpty();
    }

    [Fact]
    public void Editing_PrintedFieldHiddenFromPlayer_IsRejected()
    {
        var model = Editing();
        model.Visibility = FieldVisibilityViewModel.MasterOnly;
        model.IncludeInPrint = true;

        Validate(model).ShouldBe(["Невозможно включить в распечатки поле, скрытое от игрока."]);
    }

    [Fact]
    public void Editing_NotPrintedFieldHiddenFromPlayer_IsValid()
    {
        var model = Editing();
        model.Visibility = FieldVisibilityViewModel.MasterOnly;
        model.IncludeInPrint = false;

        Validate(model).ShouldBeEmpty();
    }

    [Fact]
    public void Editing_NonPublicNameField_IsRejected()
    {
        var model = Editing(isNameField: true);
        model.Visibility = FieldVisibilityViewModel.PlayerAndMaster;

        Validate(model).ShouldBe(["Поле, привязанное к имени персонажа, должно быть публичным (видно всем): имена персонажей показываются всем посетителям сайта."]);
    }

    [Fact]
    public void Editing_PublicNameField_IsValid() => Validate(Editing(isNameField: true)).ShouldBeEmpty();

    [Fact]
    public void Editing_FieldWithPricedVariantsHiddenFromPlayer_IsRejected()
    {
        var model = Editing(ProjectFieldViewType.Dropdown, hasPricedVariants: true);
        model.Visibility = FieldVisibilityViewModel.MasterOnly;
        model.IncludeInPrint = false;

        Validate(model).ShouldBe(["Нельзя скрыть от игрока поле, влияющее на размер взноса."]);
    }

    [Fact]
    public void Editing_PricedFieldHiddenFromPlayer_IsRejected()
    {
        var model = Editing(ProjectFieldViewType.Checkbox);
        model.Price = 100;
        model.Visibility = FieldVisibilityViewModel.MasterOnly;
        model.IncludeInPrint = false;

        Validate(model).ShouldBe(["Нельзя скрыть от игрока поле, влияющее на размер взноса."]);
    }

    [Fact]
    public void Editing_FreeFieldHiddenFromPlayer_IsValid()
    {
        var model = Editing(ProjectFieldViewType.Dropdown);
        model.Visibility = FieldVisibilityViewModel.MasterOnly;
        model.IncludeInPrint = false;

        Validate(model).ShouldBeEmpty();
    }

    [Fact]
    public void Editing_PriceOnFieldWithValues_IsRejected()
    {
        var model = Editing(ProjectFieldViewType.Dropdown);
        model.Price = 100;

        Validate(model).ShouldBe(["Поле этого типа не поддерживает ввод цены."]);
    }

    [Fact]
    public void Editing_PriceOnCheckbox_IsValid()
    {
        var model = Editing(ProjectFieldViewType.Checkbox);
        model.Price = 100;

        Validate(model).ShouldBeEmpty();
    }

    /// <summary>Модель едет в остров по webapi: режим и поля только для показа должны пережить JSON.</summary>
    [Fact]
    public void Editing_SurvivesJsonRoundTrip()
    {
        var model = Editing(ProjectFieldViewType.Dropdown, isNameField: true, hasPricedVariants: true);
        model.ShowForGroups = [new CharacterGroupIdentification(ProjectId, 5)];

        var copy = JsonSerializer.Deserialize<ProjectFieldFormViewModel>(JsonSerializer.Serialize(model)).ShouldNotBeNull();

        copy.FieldId.ShouldBe(FieldId);
        copy.IsCreating.ShouldBeFalse();
        copy.IsNameField.ShouldBeTrue();
        copy.HasPricedVariants.ShouldBeTrue();
        copy.FieldViewType.ShouldBe(ProjectFieldViewType.Dropdown);
        copy.ShowForGroups.ShouldBe(model.ShowForGroups);
        copy.Visibility.ShouldBe(FieldVisibilityViewModel.Public);
    }

    [Fact]
    public void UnknownVisibility_IsRejected()
    {
        var model = Editing();
        model.Visibility = (FieldVisibilityViewModel)7;
        model.IncludeInPrint = false;

        Validate(model).ShouldContain("Неизвестная видимость поля");
    }

    [Fact]
    public void Creating_SurvivesJsonRoundTrip()
    {
        var copy = JsonSerializer.Deserialize<ProjectFieldFormViewModel>(JsonSerializer.Serialize(Creating())).ShouldNotBeNull();

        copy.ProjectId.ShouldBe(ProjectId);
        copy.IsCreating.ShouldBeTrue();
    }
}
