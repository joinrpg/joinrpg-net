using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Services.Interfaces.Characters;

public interface ICharacterService
{
    Task<CharacterIdentification> AddCharacter(AddCharacterRequest addCharacterRequest);

    Task DeleteCharacter(DeleteCharacterRequest deleteCharacterRequest);

    Task EditCharacter(EditCharacterRequest editCharacterRequest);

    /// <summary>
    /// Меняет только настройки типа персонажа (тип, видимость, приём заявок). Группы и заполненные поля не трогает,
    /// удалённого персонажа восстанавливает, как и <see cref="EditCharacter"/>. Восстановленный персонаж покидает удалённые
    /// группы, а если других нет — попадает в корневую.
    /// </summary>
    Task SetTypeSettings(CharacterIdentification characterId, CharacterTypeInfo characterTypeInfo);

    Task SetFields(CharacterIdentification characterId, FieldLayerContainer fieldsToSet);
}
