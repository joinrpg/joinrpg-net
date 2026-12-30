using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Domain.CharacterFields;

/// <summary>
/// Что надо записать по итогам сохранения полей. Стратегии сами сущности не трогают — результат
/// применяет <see cref="FieldSaveHelper"/>.
/// </summary>
/// <param name="FieldChanges">Что изменилось в значениях полей.</param>
/// <param name="Character">
/// <c>null</c>, если персонаж не меняется: сохранение идёт в неутверждённую заявку.
/// </param>
/// <param name="ClaimFields">
/// Итоговый слой полей заявки; <c>null</c>, если заявки нет и писать некуда.
/// </param>
public record class FieldSaveResult(
    FieldChanges FieldChanges,
    CharacterUpdate? Character,
    FieldLayerContainer? ClaimFields);

/// <summary>
/// Изменения значений полей. Сравниваются начало и конец сохранения: у поля, которое очистили и тут же заполнили
/// значением по умолчанию, прежнее значение — исходное, а не пустое.
/// </summary>
/// <param name="OriginalMerged">
/// Полный слой до сохранения (<see cref="CharacterFieldLayers.GetMergedLayer"/>): есть все поля проекта, в том числе
/// пустые и не изменившиеся. Отсюда берутся прежние значения. При сохранении в непринятую заявку непубличные поля
/// персонажа, которых нет в самой заявке, здесь пустые, даже если у персонажа они заполнены.
/// </param>
/// <param name="Changes">Неполный слой: только изменившиеся поля, с новыми значениями.</param>
public record class FieldChanges(FieldLayerContainer OriginalMerged, FieldLayerContainer Changes);

/// <summary>Изменения персонажа по итогам сохранения полей.</summary>
/// <param name="Fields">Итоговый слой полей персонажа.</param>
/// <param name="Description">
/// <c>null</c> — описание не трогать: у проекта не настроено поле описания персонажа.
/// Пустое описание — это не <c>null</c>, а <see cref="MarkdownString"/> с пустой строкой.
/// </param>
public record class CharacterUpdate(
    FieldLayerContainer Fields,
    string CharacterName,
    MarkdownString? Description,
    IReadOnlyCollection<CharacterGroupIdentification> ParentGroupIds);
