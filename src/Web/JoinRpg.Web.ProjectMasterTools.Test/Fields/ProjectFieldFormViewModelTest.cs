using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Nodes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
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

    private static ProjectFieldFormViewModel Creating() => new()
    {
        ProjectId = ProjectId,
        Name = "Поле",
        Visibility = FieldVisibilityViewModel.PlayerAndMaster,
        EditAccess = FieldEditAccessViewModel.MasterOnly,
    };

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
            EditAccess = FieldEditAccessViewModel.MasterOnly,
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
    public void CreatingByDefault_IsOptionalCharacterStringField()
    {
        var model = new ProjectFieldFormViewModel { ProjectId = ProjectId };

        model.IsCreating.ShouldBeTrue();
        model.FieldBoundTo.ShouldBe(FieldBoundToViewModel.Character);
        model.FieldViewType.ShouldBe(ProjectFieldViewType.String);
        model.MandatoryStatus.ShouldBe(MandatoryStatusViewType.Optional);
    }

    /// <summary>
    /// Страница, открытая до выкатки ADR037, шлёт только галочки: ошибка с объяснением, а не молчаливое «только мастер».
    /// </summary>
    [Fact]
    public void JsonWithoutEditAccess_IsRejected()
    {
        var json = ToJson(Editing());
        json.Remove("editAccess").ShouldBeTrue();
        json["canPlayerEdit"] = true;
        json["showForUnApprovedClaim"] = true;

        Validate(FromJson(json)).ShouldBe([EditAccessError]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadOnly_IsValid_EvenWhenHiddenFromPlayer(bool creating)
    {
        var model = ForMode(creating);
        model.EditAccess = FieldEditAccessViewModel.ReadOnly;
        model.Visibility = FieldVisibilityViewModel.MasterOnly;
        model.IncludeInPrint = false;

        Validate(FromJson(ToJson(model))).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, MandatoryStatusViewType.Recommended)]
    [InlineData(true, MandatoryStatusViewType.Required)]
    [InlineData(false, MandatoryStatusViewType.Recommended)]
    [InlineData(false, MandatoryStatusViewType.Required)]
    public void ReadOnlyMandatory_IsRejected(bool creating, MandatoryStatusViewType status)
    {
        var model = ForMode(creating);
        model.EditAccess = FieldEditAccessViewModel.ReadOnly;
        model.MandatoryStatus = status;

        Validate(model).ShouldBe(["Поле только для чтения не может быть обязательным или рекомендованным: заполнить его было бы некому."]);
    }

    [Fact]
    public void Editing_ReadOnlyNameField_IsRejected()
    {
        var model = Editing(isNameField: true);
        model.EditAccess = FieldEditAccessViewModel.ReadOnly;

        Validate(model).ShouldBe(["Поле, привязанное к имени персонажа, не может быть только для чтения: персонажа нельзя было бы назвать и переименовать."]);
    }

    /// <summary>Форма приводит значения числом: новое значение настройки не должно остаться без варианта в форме.</summary>
    [Fact]
    public void EditAccessOptions_MatchDomain()
        => Enum.GetValues<FieldEditAccessViewModel>().Select(v => (ProjectFieldEditAccess)v)
            .ShouldBe(Enum.GetValues<ProjectFieldEditAccess>(), ignoreOrder: true);

    [Theory]
    [InlineData(4)]
    [InlineData(-1)]
    public void JsonWithUnsupportedEditAccess_IsRejected(int editAccess)
    {
        var json = ToJson(Editing());
        json["editAccess"] = editAccess;

        Validate(FromJson(json)).ShouldBe([EditAccessError]);
    }

    /// <summary>
    /// Старый под прочтёт из JSON новой страницы только галочки и должен получить ту же настройку.
    /// </summary>
    [Theory]
    [InlineData(FieldEditAccessViewModel.MasterOnly, false, true)]
    [InlineData(FieldEditAccessViewModel.PlayerAfterApproval, true, false)]
    [InlineData(FieldEditAccessViewModel.Player, true, true)]
    public void Json_ContainsLegacyFlags(FieldEditAccessViewModel editAccess, bool canPlayerEdit, bool showForUnApprovedClaim)
    {
        var model = Editing();
        model.EditAccess = editAccess;

        var json = ToJson(model);

        json["canPlayerEdit"].ShouldNotBeNull().GetValue<bool>().ShouldBe(canPlayerEdit);
        json["showForUnApprovedClaim"].ShouldNotBeNull().GetValue<bool>().ShouldBe(showForUnApprovedClaim);
        ProjectFieldEditAccessExtensions.FromFlags(canPlayerEdit, showForUnApprovedClaim).ShouldBe((ProjectFieldEditAccess)editAccess);
    }

    [Fact]
    public void LegacyFlagsInJson_AreIgnored()
    {
        var json = ToJson(Editing());
        json["editAccess"] = (int)FieldEditAccessViewModel.PlayerAfterApproval;
        json["canPlayerEdit"] = false;
        json["showForUnApprovedClaim"] = true;

        var model = FromJson(json);

        model.EditAccess.ShouldBe(FieldEditAccessViewModel.PlayerAfterApproval);
        Validate(model).ShouldBeEmpty();
    }

    private const string EditAccessError = "Укажите, кто может менять поле.";

    // Настройки JSON — как у webapi и HttpClient острова
    private static JsonObject ToJson(ProjectFieldFormViewModel model)
        => JsonSerializer.SerializeToNode(model, JsonSerializerOptions.Web).ShouldNotBeNull().AsObject();

    private static ProjectFieldFormViewModel FromJson(JsonObject json)
        => json.Deserialize<ProjectFieldFormViewModel>(JsonSerializerOptions.Web).ShouldNotBeNull();

    [Fact]
    public void EmptyName_IsRejected()
    {
        var model = Creating();
        model.Name = "";

        Validate(model).ShouldBe(["Укажите название поля"]);
    }

    [Theory]
    [InlineData(true, FieldEditAccessViewModel.Player)]
    [InlineData(true, FieldEditAccessViewModel.PlayerAfterApproval)]
    [InlineData(false, FieldEditAccessViewModel.Player)]
    [InlineData(false, FieldEditAccessViewModel.PlayerAfterApproval)]
    public void PlayerEditableFieldHiddenFromPlayer_IsRejected(bool creating, FieldEditAccessViewModel editAccess)
    {
        var model = ForMode(creating);
        model.Visibility = FieldVisibilityViewModel.MasterOnly;
        model.EditAccess = editAccess;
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

    [Theory]
    [InlineData(FieldEditAccessViewModel.Player)]
    [InlineData(FieldEditAccessViewModel.PlayerAfterApproval)]
    public void PublicPlayerEditableField_IsValid(FieldEditAccessViewModel editAccess)
    {
        var model = Editing();
        model.Visibility = FieldVisibilityViewModel.Public;
        model.EditAccess = editAccess;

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
