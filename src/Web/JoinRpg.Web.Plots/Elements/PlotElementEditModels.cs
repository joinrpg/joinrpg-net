using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.Web.Plots.Elements;

/// <summary>
/// Поля вводной, общие для создания и правки.
/// </summary>
/// <remarks>
/// Форма помнит и то, что для выбранного типа не показывает (мастер мог переключить тип). Поэтому на сервер
/// отправлять надо не сами поля, а <see cref="IsMasterOnlyText"/> и <see cref="RolesListForType"/>.
/// </remarks>
[JsonPolymorphic]
[JsonDerivedType(typeof(PlotElementCreateViewModel), "create")]
[JsonDerivedType(typeof(PlotElementEditViewModel), "edit")]
public abstract class PlotElementViewModelBase : IValidatableObject
{
    [ReadOnly(true)]
    public required ProjectIdentification ProjectId { get; init; }

    /// <summary>Обязателен для всех типов, кроме вводной-сетки, — см. <see cref="Validate"/>.</summary>
    [Display(Name = "Текст вводной")]
    public string Content { get; set; } = "";

    [Display(Name = "TODO (что доделать для мастеров)"), DataType(DataType.MultilineText)]
    public string TodoField { get; set; } = "";

    [Display(Name = "Привязка к персонажам", Description = "Тех, кому предназначена эта вводная, можно добавить сейчас или позже.")]
    public CharacterIdentification[] TargetCharacters { get; set; } = [];

    [Display(Name = "Привязка к группам")]
    public CharacterGroupIdentification[] TargetGroups { get; set; } = [];

    [Display(Name = "Тип")]
    public PlotElementTypeView ElementType { get; set; }

    /// <summary>Сетка ролей для вводной-сетки (ADR029); для остальных типов не заполняется.</summary>
    [Display(Name = "Сетка ролей", Description = "Сетка, которая отображается у персонажа вместо текста вводной.")]
    public ProjectRolesListIdentification? ProjectRolesListId { get; set; }

    [Display(Name = "Мастерский текст", Description = "Ни к чему не привязывать. Игроки не увидят; откроется всем, только если после игры опубликовать сюжет игры для всех.")]
    public bool IsMasterOnly { get; set; }

    /// <summary>Мастерским может быть только обычный текст: у раздатки и сетки галочки нет.</summary>
    [JsonIgnore]
    public bool IsMasterOnlyText => IsMasterOnly && ElementType == PlotElementTypeView.RegularPlot;

    /// <summary>Сетка ролей — только у вводной-сетки.</summary>
    [JsonIgnore]
    public ProjectRolesListIdentification? RolesListForType => ElementType == PlotElementTypeView.RoleGrid ? ProjectRolesListId : null;

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // JSON, в отличие от биндера форм, пропускает числа, которых в перечислении нет.
        if (!Enum.IsDefined(ElementType))
        {
            yield return new ValidationResult("Неизвестный тип вводной", [nameof(ElementType)]);
        }
        else if (ElementType == PlotElementTypeView.RoleGrid)
        {
            if (ProjectRolesListId is null)
            {
                yield return new ValidationResult("Выберите сетку ролей", [nameof(ProjectRolesListId)]);
            }
        }
        else if (string.IsNullOrWhiteSpace(Content))
        {
            yield return new ValidationResult(
                ElementType == PlotElementTypeView.Handout ? "Укажите, что выдать" : "Заполните текст вводной",
                [nameof(Content)]);
        }
    }
}

public class PlotElementCreateViewModel : PlotElementViewModelBase
{
    [ReadOnly(true)]
    public required bool HasPlotEditAccess { get; set; }

    // Проверяется в Validate, а не атрибутом: ошибка атрибута не дала бы показать остальные ошибки формы.
    [Display(Name = "Сюжет", Description = "Сюжет выступает в роли папки для вводных")]
    public PlotFolderIdentification? PlotFolderId { get; set; }

    [Display(Name = "Сразу опубликовать", Description = "Показать игрокам, к которым вводная привязана. Публиковать можно только законченную вводную (с пустым TODO) и заполненной привязкой.")]
    public bool PublishNow { get; set; }

    /// <summary>У раздатки галочки «Сразу опубликовать» нет.</summary>
    [JsonIgnore]
    public bool PublishNowForType => PublishNow && ElementType != PlotElementTypeView.Handout;

    public static string GetDefaultContent() => "# Заголовок вводной\n\n---\n";

    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PlotFolderId is null)
        {
            yield return new ValidationResult("Выберите сюжет", [nameof(PlotFolderId)]);
        }
        foreach (var error in base.Validate(validationContext))
        {
            yield return error;
        }
        if (!PublishNowForType)
        {
            yield break;
        }
        if (!string.IsNullOrWhiteSpace(TodoField))
        {
            yield return new ValidationResult("Сразу опубликовать можно только законченную вводную: очистите TODO или снимите галочку", [nameof(PublishNow)]);
        }
        if (!IsMasterOnlyText && TargetCharacters is not { Length: > 0 } && TargetGroups is not { Length: > 0 })
        {
            yield return new ValidationResult("Чтобы опубликовать вводную, привяжите её к персонажу или группе", [nameof(PublishNow)]);
        }
    }
}

public class PlotElementEditViewModel : PlotElementViewModelBase
{
    [ReadOnly(true)]
    public required PlotElementIdentification ElementId { get; init; }

    [ReadOnly(true), Display(Name = "Статус")]
    public PlotStatus Status { get; set; }

    /// <summary>Определяет, что форма даёт менять (<see cref="OnlyTextEditable"/>); само право проверяет сервис.</summary>
    [ReadOnly(true)]
    public bool HasManageAccess { get; set; }

    [ReadOnly(true)]
    public bool HasPublishedVersion { get; set; }

    /// <summary>
    /// Без права редактора сюжетов в опубликованной вводной меняются только текст и TODO, остальное форма лишь показывает.
    /// </summary>
    [JsonIgnore]
    public bool OnlyTextEditable => HasPublishedVersion && !HasManageAccess;

    /// <summary>Название сетки — чтобы показать её, когда менять нельзя.</summary>
    [ReadOnly(true)]
    public string? ProjectRolesListName { get; set; }

    [ReadOnly(true)]
    public TargetsInfo? Target { get; set; }
    public string? PlotFolderName { get; set; }
}
