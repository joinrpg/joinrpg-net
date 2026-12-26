namespace JoinRpg.Web.ProjectCommon;

/// <param name="IsRoot">
/// Корневая группа проекта. Пустой <see cref="FullPath"/> маркером корня быть не может: у прямых
/// детей корня путь тоже пуст (генератор срезает имя корня из пути родителя).
/// </param>
public record CharacterGroupDto(
    CharacterGroupIdentification CharacterGroupId,
    string Name,
    string[] FullPath,
    bool IsPublic,
    bool IsSpecial,
    bool IsRoot = false)
{
}
