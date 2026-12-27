using System.Text.Json;

namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Запрос на создание нового персонажа
/// </summary>
public class CreateCharacterRequest
{
    /// <summary>
    /// Тип персонажа
    /// </summary>
    public CharacterTypeApi CharacterType { get; set; } = CharacterTypeApi.Player;

    /// <summary>
    /// Горячий персонаж — показывается в первую очередь при поиске (только для типов Player и Slot)
    /// </summary>
    public bool IsHot { get; set; } = false;

    /// <summary>
    /// Игроки могут сами подавать заявки на персонажа (по умолчанию — да). Если false, попасть на него можно
    /// только через мастера: приглашением или переносом заявки. Горячий персонаж обязан принимать заявки.
    /// Для типа NonPlayer значение не используется: NPC заявок не принимает.
    /// </summary>
    public bool IsAcceptingClaims { get; set; } = true;

    /// <summary>
    /// Видимость персонажа
    /// </summary>
    public CharacterVisibilityApi CharacterVisibility { get; set; } = CharacterVisibilityApi.Public;

    /// <summary>
    /// Сколько персонажей можно создать из шаблона (только для типа Slot; null — без ограничений)
    /// </summary>
    public int? SlotLimit { get; set; }

    /// <summary>
    /// Название шаблона (только для типа Slot). Обязательно, если в проекте нет поля с именем персонажа;
    /// если такое поле есть — не используется, имя нужно передать в FieldValues
    /// </summary>
    public string? SlotName { get; set; }

    /// <summary>
    /// Значения полей персонажа. Ключ — идентификатор поля, значение — JSON-значение поля.
    /// Заполнить можно только доступные персонажу поля, иначе 400: персонаж создаётся в корневой группе, поэтому поле,
    /// ограниченное другой обычной группой, заполнить при создании нельзя. Поле, которое открывает вариант
    /// другого поля, можно передать вместе с этим вариантом. Поля заявки (BoundTo = Claim) передавать нельзя: заявки
    /// у нового персонажа ещё нет
    /// </summary>
    public Dictionary<int, JsonElement> FieldValues { get; set; } = new();
}

/// <summary>
/// Тип персонажа
/// </summary>
public enum CharacterTypeApi
{
    /// <summary>
    /// Персонаж для игрока
    /// </summary>
    Player,

    /// <summary>
    /// Внеигровой персонаж (NPC) — заявки не принимаются
    /// </summary>
    NonPlayer,

    /// <summary>
    /// Шаблон — персонаж-шаблон, допускающий несколько заявок
    /// </summary>
    Slot,
}

/// <summary>
/// Видимость персонажа для участников
/// </summary>
public enum CharacterVisibilityApi
{
    /// <summary>
    /// Персонаж и его игрок видны всем
    /// </summary>
    Public,

    /// <summary>
    /// Персонаж, его имя и публичные поля видны всем, но кто его играет — скрыто
    /// </summary>
    PlayerHidden,

    /// <summary>
    /// Персонаж виден только мастерам
    /// </summary>
    Private,
}
