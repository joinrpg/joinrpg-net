namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Кто может менять значение поля
/// </summary>
public enum FieldEditAccessApi
{
    /// <summary>
    /// Только мастер
    /// </summary>
    MasterOnly,

    /// <summary>
    /// Мастер и игрок, но игрок — только после принятия заявки
    /// </summary>
    PlayerAfterApproval,

    /// <summary>
    /// Мастер и игрок, в том числе до принятия заявки
    /// </summary>
    Player,
}
