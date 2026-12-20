using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Web.ProjectMasterTools.Fields;

/// <summary>
/// Кто видит поле — <see cref="ProjectFieldVisibility"/> с подписями для формы. Значения в том же порядке,
/// переводятся приведением. Одним выбором, а не парой флагов: «публичное, но скрыто от игрока» невыразимо.
/// </summary>
public enum FieldVisibilityViewModel
{
    [Display(Name = "Только мастерам", Description = "Поле видят только мастера")]
    MasterOnly = ProjectFieldVisibility.MasterOnly,

    [Display(Name = "Игроку", Description = "Поле видят мастера и игрок своего персонажа или заявки")]
    PlayerAndMaster = ProjectFieldVisibility.PlayerAndMaster,

    [Display(Name = "Всем", Description = "Поле видят все посетители сайта")]
    Public = ProjectFieldVisibility.Public,
}
