using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Services.Impl.Projects.Create;

namespace JoinRpg.Services.Impl.Test.Projects;

/// <summary>
/// Копия поля при клонировании проекта должна проходить проверку настроек сервиса, даже если
/// исходное поле сохранено до появления правил.
/// </summary>
public class CloneProjectFieldSettingsTest
{
    private readonly MockedProject mock = new();

    private ProjectFieldInfo AddHiddenDropdown(bool variantIsActive) => mock.AddField(f =>
    {
        f.FieldType = ProjectFieldType.Dropdown;
        f.CanPlayerView = false;
        f.IncludeInPrint = true;
        f.DropdownValues =
        [
            new ProjectFieldDropdownValue
            {
                ProjectFieldDropdownValueId = 100,
                Label = "Платный вариант",
                IsActive = variantIsActive,
                Price = 500,
                Description = new MarkdownDbValue(),
                MasterDescription = new MarkdownDbValue(),
            },
        ];
    });

    /// <summary>
    /// Активное платное значение скопируется — копия влияет на взнос, и игрок должен её видеть.
    /// </summary>
    [Fact]
    public void HiddenFieldWithActivePricedVariant_BecomesVisible()
    {
        var copy = CloneProjectHelper.GetValidSettingsForCopy(AddHiddenDropdown(variantIsActive: true));

        copy.ProjectFieldVisibility.ShouldBe(ProjectFieldVisibility.PlayerAndMaster);
        copy.IncludeInPrint.ShouldBeTrue();
        // Значения у копии те же (единственное — активное): так её проверит UpdateFieldParams, когда они скопированы
        FieldSettingsRules.GetViolations(copy).ShouldBeEmpty();
    }

    /// <summary>
    /// Неактивные значения не копируются: из-за них поле не раскрываем, а из распечаток скрытое поле убираем.
    /// </summary>
    [Fact]
    public void HiddenFieldWithInactivePricedVariant_StaysHidden()
    {
        var copy = CloneProjectHelper.GetValidSettingsForCopy(AddHiddenDropdown(variantIsActive: false));

        copy.ProjectFieldVisibility.ShouldBe(ProjectFieldVisibility.MasterOnly);
        copy.IncludeInPrint.ShouldBeFalse();
        // Проверять сам результат правилами бессмысленно: в нём осталось исходное неактивное платное значение,
        // а у настоящей копии его не будет.
    }

    /// <summary>
    /// Старое непубличное поле-имя копируется публичным (#965) и, значит, видимым игроку.
    /// </summary>
    [Fact]
    public void NotPublicNameField_BecomesPublicAndVisible()
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.IsPublic = false;
            f.CanPlayerView = false;
        });
        mock.Project.Details.CharacterNameField = mock.Project.ProjectFields
            .Single(f => f.ProjectFieldId == field.Id.ProjectFieldId);
        mock.ReInitProjectInfo();

        var copy = CloneProjectHelper.GetValidSettingsForCopy(mock.ProjectInfo.GetFieldById(field.Id));

        copy.ProjectFieldVisibility.ShouldBe(ProjectFieldVisibility.Public);
    }
}
