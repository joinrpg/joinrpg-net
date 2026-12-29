using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Web.ProjectMasterTools.Fields;

/// <summary>
/// Кто может менять значение поля — <see cref="ProjectFieldEditAccess"/> с подписями для формы. Значения те же,
/// переводятся приведением.
/// </summary>
public enum FieldEditAccessViewModel
{
    [Display(Name = "Только мастер")]
    MasterOnly = ProjectFieldEditAccess.MasterOnly,

    [Display(Name = "Игрок, только после принятия заявки")]
    PlayerAfterApproval = ProjectFieldEditAccess.PlayerAfterApproval,

    // Пояснение относится к обоим вариантам с игроком. У всей настройки его не ставим: оно слилось бы с пояснением к ReadOnly
    [Display(
        Name = "Игрок, в том числе до принятия заявки",
        Description = "Для полей типа выбор/мультивыбор можно запретить игроку выставление каждого значения в отдельности в свойствах значения")]
    Player = ProjectFieldEditAccess.Player,

    [Display(
        Name = "Никто, поле только для чтения",
        Description = "Значение не меняет даже мастер. Чтобы исправить его, временно выберите здесь другой вариант")]
    ReadOnly = ProjectFieldEditAccess.ReadOnly,
}
