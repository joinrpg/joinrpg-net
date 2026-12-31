using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Characters;

/// <summary>
/// Персонаж, которого ещё нет: мастер только открыл форму создания.
/// </summary>
/// <remarks>
/// Нужен, чтобы решить, какие поля доступны будущему персонажу. <see cref="CharacterInfo"/> здесь не годится:
/// он описывает сохранённого персонажа, а у нового нет ни id, ни автора, ни дат, ни заявок.
/// </remarks>
/// <param name="projectInfo">Проект, в котором создаётся персонаж.</param>
/// <param name="characterType">Тип будущего персонажа.</param>
/// <param name="directGroupIds">Группы, в которых персонаж будет состоять напрямую.</param>
public sealed class NewCharacterTarget(
    ProjectInfo projectInfo,
    CharacterType characterType,
    IReadOnlyCollection<CharacterGroupIdentification> directGroupIds) : IFieldAvailabilityTarget
{
    public ProjectInfo ProjectInfo { get; } = projectInfo;

    public CharacterType CharacterType { get; } = characterType;

    public IReadOnlyCollection<CharacterGroupIdentification> ParentGroupIdsToTop { get; }
        = [.. projectInfo.GroupTree.GetParentGroupIdsIncludingThis(directGroupIds)];
}
