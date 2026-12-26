using System.ComponentModel.DataAnnotations;

namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Новые настройки существующего персонажа. Это полный набор, а не изменения: тип, видимость, горячесть и приём
/// заявок передавать обязательно, чтобы пропущенная настройка не сбросилась молча. Текущие значения есть
/// в <see cref="CharacterInfo"/>. Удалённый персонаж при этом восстанавливается.
/// </summary>
public class CharacterSettingsRequest
{
    /// <summary>
    /// Тип персонажа. Нельзя сменить, пока у персонажа есть активные заявки
    /// </summary>
    public required CharacterTypeApi CharacterType { get; set; }

    /// <summary>
    /// Видимость персонажа
    /// </summary>
    public required CharacterVisibilityApi CharacterVisibility { get; set; }

    /// <summary>
    /// Горячий персонаж — показывается в первую очередь при поиске. Для типа NonPlayer должно быть false, иначе 400
    /// </summary>
    public required bool IsHot { get; set; }

    /// <summary>
    /// Игроки могут сами подавать заявки на персонажа. Горячий персонаж и шаблон проекта по умолчанию обязаны
    /// принимать заявки. Для типа NonPlayer значение не используется: NPC заявок не принимает, и при чтении у него
    /// всегда false. Превращая NPC в персонажа для игрока или шаблон, задайте значение явно, а не берите прочитанное.
    /// </summary>
    public required bool IsAcceptingClaims { get; set; }

    /// <summary>
    /// Сколько персонажей ещё можно создать из шаблона (null — без ограничений). Для других типов должно быть null, иначе 400
    /// </summary>
    [Range(0, int.MaxValue)]
    public int? SlotLimit { get; set; }

    /// <summary>
    /// Название шаблона. Для других типов должно быть null, иначе 400. Обязательно, если в проекте нет поля с именем персонажа;
    /// если такое поле есть — не используется, имя меняется записью этого поля.
    /// Если сделать из шаблона обычного персонажа, название останется его именем
    /// </summary>
    public string? SlotName { get; set; }
}
