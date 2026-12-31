using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Web.Models.Characters;

public class AddCharacterViewModel : CharacterViewModelBase
{
    /// <param name="projectInfo">Проект, в котором создаётся персонаж.</param>
    /// <param name="groupId">Группа, по которой считается доступность полей. Должна быть в проекте.</param>
    /// <param name="currentUserId">Мастер, который создаёт персонажа.</param>
    public AddCharacterViewModel Fill(ProjectInfo projectInfo, CharacterGroupIdentification groupId, UserIdentification currentUserId)
    {
        ProjectId = projectInfo.ProjectId;
        CharacterTypeInfo = CharacterTypeInfo.Default();
        var character = new NewCharacterTarget(projectInfo, CharacterTypeInfo.CharacterType, [groupId]);
        FillFields(projectInfo, CustomFieldsViewModel.ForNewCharacter(
            character,
            AccessArgumentsFactory.CreateForNewCharacter(character, currentUserId)));
        return this;
    }

    [Display(Name = "Добавить еще одного персонажа", Description = "После сохранения продолжить добавлять персонажей в эту группу")]
    public bool ContinueCreating { get; set; }
}
