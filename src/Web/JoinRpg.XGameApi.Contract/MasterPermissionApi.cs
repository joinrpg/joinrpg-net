namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Право мастера в JoinRpg. В x-game-api уходит числом, поэтому новые значения добавлять только в конец.
/// </summary>
public enum MasterPermissionApi
{
    /// <summary>
    /// Настраивать поля
    /// </summary>
    CanChangeFields,

    /// <summary>
    /// Менять настройки проекта
    /// </summary>
    CanChangeProjectProperties,

    /// <summary>
    /// Выдавать доступ другим мастерам
    /// </summary>
    CanGrantRights,

    /// <summary>
    /// Управлять заявками
    /// </summary>
    CanManageClaims,

    /// <summary>
    /// Редактировать ролевку: персонажей и группы
    /// </summary>
    CanEditRoles,

    /// <summary>
    /// Управлять финансами
    /// </summary>
    CanManageMoney,

    /// <summary>
    /// Делать массовые рассылки
    /// </summary>
    CanSendMassMails,

    /// <summary>
    /// Управлять сюжетами
    /// </summary>
    CanManagePlots,

    /// <summary>
    /// Настраивать поселение: типы проживания и комнаты
    /// </summary>
    CanManageAccommodation,

    /// <summary>
    /// Расселять игроков
    /// </summary>
    CanSetPlayersAccommodations,
}
