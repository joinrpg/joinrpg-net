namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// К чему привязано значение поля
/// </summary>
public enum FieldBoundToApi
{
    /// <summary>
    /// Поле персонажа — значение хранится у персонажа и задаётся в том числе при его создании
    /// </summary>
    Character,

    /// <summary>
    /// Поле заявки — значение хранится у заявки; при создании персонажа переданное значение
    /// молча игнорируется (ошибки не будет)
    /// </summary>
    Claim,
}
