namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Кому видно значение поля
/// </summary>
public enum FieldVisibilityApi
{
    /// <summary>
    /// Только мастерам
    /// </summary>
    MasterOnly,

    /// <summary>
    /// Мастерам и игроку персонажа (для поля заявки — автору заявки)
    /// </summary>
    PlayerAndMaster,

    /// <summary>
    /// Всем
    /// </summary>
    Public,
}
