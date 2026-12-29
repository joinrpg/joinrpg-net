using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Web.ProjectMasterTools.Fields;

/// <summary>
/// Кто может менять значение поля — <see cref="ProjectFieldEditAccess"/> с подписями для формы. Значения те же,
/// переводятся приведением. <see cref="ProjectFieldEditAccess.ReadOnly"/> здесь намеренно нет: выбрать его пока
/// нельзя (ADR037, PR 5), и форма отклоняет его как любое число вне перечисления.
/// </summary>
public enum FieldEditAccessViewModel
{
    [Display(Name = "Только мастер")]
    MasterOnly = ProjectFieldEditAccess.MasterOnly,

    [Display(Name = "Игрок, только после принятия заявки")]
    PlayerAfterApproval = ProjectFieldEditAccess.PlayerAfterApproval,

    [Display(Name = "Игрок, в том числе до принятия заявки")]
    Player = ProjectFieldEditAccess.Player,
}
