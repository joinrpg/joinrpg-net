using JoinRpg.Services.Interfaces.ProjectMetadata;
using JoinRpg.Services.Interfaces.Projects;
using ProjectRolesList = JoinRpg.DomainTypes.ProjectMetadata.ProjectRolesList;

namespace JoinRpg.Services.Impl.Projects;

internal partial class CreateProjectService
{

    private async Task SetupConventionProgram(CreateProjectRequest request, ProjectIdentification projectId, CharacterGroupIdentification rootCharacterGroupId)
    {
        var name = await CreateField(projectId, "Название мероприятия", ProjectFieldType.String, MandatoryStatus.Required, editAccess: ProjectFieldEditAccess.Player);
        var defaultChar = await CreateTopLevelCharacterSlot(projectId, rootCharacterGroupId, "Хочу заявить мероприятие", name);

        await projectService.SetClaimSettings(projectId,
            new ProjectClaimSettings(defaultChar, StrictlyOneCharacter: false, AutoAcceptClaims: false, IsAcceptingClaims: false, IsPublicProject: true));

        var description = await CreateField(projectId, "Описание мероприятия", ProjectFieldType.Text, editAccess: ProjectFieldEditAccess.Player);
        await fieldSetupService.SetFieldSettingsAsync(new FieldSettingsRequest() { ProjectId = projectId, DescriptionField = description, NameField = name });
        _ = await CreateField(projectId, "Время проведения мероприятия", ProjectFieldType.ScheduleTimeSlotField, fieldHint: "Здесь вы можете указать, когда проводится мероприятие. Настройте в свойствах поля возможное время проведения");
        _ = await CreateField(projectId, "Место проведения мероприятия", ProjectFieldType.ScheduleRoomField, fieldHint: "Здесь вы можете указать, где проводится мероприятие. Настройте в свойствах поля конкретные помещения");
        // Публичное, но игрок его не меняет: если поле пустое, ведущим считается сам игрок (#4512)
        var speaker = await CreateField(projectId, "Ведущий", ProjectFieldType.ScheduleAuthorField, fieldHint: "Кто ведёт мероприятие. Если поле не заполнено, ведущим считается игрок, подавший заявку");

        await projectService.SetContactSettings(projectId, ProjectProfileRequirementSettings.AllNotRequired with { RequireTelegram = MandatoryStatus.Recommended });

        // Первая созданная сетка ролей будет дефолтной
        await projectRolesListService.CreateAsync(new ProjectRolesList(projectId, "Мероприятия", [description, speaker], RolesGridGroupsViewMode.Sections, ShowRolesFilter.TakenOnly));

        await AddRoleTimeRobot(projectId);
    }

    private async Task SetupConventionParticipant(CreateProjectRequest request, ProjectIdentification projectId, CharacterGroupIdentification rootCharacterGroupId)
    {
        await fieldSetupService.SetFieldSettingsAsync(
            new FieldSettingsRequest()
            {
                ProjectId = projectId,
                DescriptionField = null,
                NameField = null
            });

        var defaultChar = await CreateTopLevelCharacterSlot(projectId, rootCharacterGroupId, "Участник конвента", null);
        await projectService.SetAccommodationSettings(projectId, enableAccommodation: true);

        await projectService.SetClaimSettings(projectId,
            new ProjectClaimSettings(defaultChar, StrictlyOneCharacter: true, AutoAcceptClaims: true, IsAcceptingClaims: false, IsPublicProject: true));

        _ = await accommodationTypeService.CreateAccommodationType(
            projectId,
            new AccommodationTypeRequest(
                Name: "Вид поселения для примера",
                Description: new MarkdownString("Измените свойства поселения в настройках"),
                Cost: 0,
                Capacity: 1,
                IsPlayerSelectable: true));

        // Гостевое поселение заводится сразу: большинству конвентов нужен вариант «проживание
        // с самостоятельным выбором условий» без комнат и лимита мест (#1945).
        _ = await accommodationTypeService.CreateAccommodationType(
            projectId,
            new AccommodationTypeRequest(
                Name: "Гостевое поселение",
                Description: new MarkdownString("Бесконечное число мест, без комнат — например, своя палатка"),
                Cost: 0,
                Capacity: 1,
                IsPlayerSelectable: true,
                IsInfinite: true));

        await projectService.SetContactSettings(projectId, ProjectProfileRequirementSettings.AllNotRequired with { RequireTelegram = MandatoryStatus.Recommended, RequireRealName = MandatoryStatus.Required });

        // Первая созданная сетка ролей будет дефолтной
        await projectRolesListService.CreateAsync(
            new ProjectRolesList(projectId, "Участники", [], RolesGridGroupsViewMode.Sections, ShowRolesFilter.All)
            {
                PlayerAvatar = PlayerAvatarMode.Large,
            });
    }

    private async Task SetupLarp(CreateProjectRequest request, ProjectIdentification projectId, CharacterGroupIdentification rootCharacterGroupId)
    {
        var name = await CreateField(projectId, "Имя персонажа", ProjectFieldType.String, MandatoryStatus.Required);
        var description = await CreateField(projectId, "Описание персонажа", ProjectFieldType.Text);
        await fieldSetupService.SetFieldSettingsAsync(new FieldSettingsRequest() { ProjectId = projectId, DescriptionField = description, NameField = name });
        var defaultChar = await CreateTopLevelCharacterSlot(projectId, rootCharacterGroupId, "Хочу на игру", name);

        await projectService.SetClaimSettings(projectId,
            new ProjectClaimSettings(defaultChar, StrictlyOneCharacter: true, AutoAcceptClaims: false, IsAcceptingClaims: false, IsPublicProject: true));

        await projectService.SetContactSettings(projectId, ProjectProfileRequirementSettings.AllNotRequired with { RequireTelegram = MandatoryStatus.Recommended });

        // Первая созданная сетка ролей будет дефолтной
        await projectRolesListService.CreateAsync(new ProjectRolesList(projectId, "Все роли", [description], RolesGridGroupsViewMode.Tree, ShowRolesFilter.All));
        await projectRolesListService.CreateAsync(new ProjectRolesList(projectId, "Горячие роли", [description], RolesGridGroupsViewMode.None, ShowRolesFilter.HotOnly));
        await projectRolesListService.CreateAsync(new ProjectRolesList(projectId, "Вакантные роли", [description], RolesGridGroupsViewMode.None, ShowRolesFilter.VacantOnly));
    }
}
