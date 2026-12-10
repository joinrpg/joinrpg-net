using JoinRpg.Domain;
using JoinRpg.Services.Interfaces.ProjectMetadata;

namespace JoinRpg.Services.Impl.Projects.Metadata;

internal class ProjectRolesListService(
    IProjectPropsService projectPropsService,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor,
    ILogger<ProjectRolesListService> logger)
    : IProjectRolesListService
{
    public async Task<ProjectRolesList> CreateAsync(ProjectRolesList model)
    {
        // На пути создания/обновления настройка всегда сохранённая (id задан, хотя бы временный).
        var modelId = model.ProjectRolesListId ?? throw new InvalidOperationException("Нельзя сохранить транзиентную сетку ролей без id");
        logger.LogInformation("Создаём сетку ролей {Name} для проекта {ProjectId}", model.Name, modelId.ProjectId);

        var entity = await projectPropsService.ChangeProjectProperties(
            modelId.ProjectId,
            Permission.CanManageClaims,
            ProjectActiveRequirement.AllowBlocked, // сетки ролей не восстанавливают (ADR023)
            model,
            ctx =>
            {
                ValidateGroupsViewMode(ctx.Request, ctx.ProjectInfo);

                // Для создания игнорируем переданный ID, база данных сгенерирует новый
                var entity = CreateEntity(ctx.Request);
                UpdateEntity(entity, ctx.Request);
                MarkFieldsUsed(ctx.Project, ctx.Request);
                ctx.Project.ProjectRolesLists.Add(entity);

                // Первая сетка ролей проекта становится сеткой по умолчанию (например, создание
                // проекта может сразу добавить несколько сеток — по умолчанию становится первая из них).
                // Навигационное свойство, а не Id: сущность ещё не сохранена, EF проставит FK при SaveChanges.
                if (ctx.Project.Details.DefaultProjectRolesListId is null)
                {
                    ctx.Project.Details.DefaultProjectRolesList = entity;
                }

                return entity;
            });

        logger.LogInformation("Создана сетка ролей {ProjectRolesListId} с именем {Name}", entity.ProjectRolesListId, model.Name);

        // ProjectRolesListId генерируется БД при SaveChanges — читаем уже после возврата из сервиса.
        return ToDomain(entity);
    }

    public async Task<ProjectRolesList> UpdateAsync(ProjectRolesList model)
    {
        var modelId = model.ProjectRolesListId ?? throw new InvalidOperationException("Нельзя сохранить транзиентную сетку ролей без id");
        logger.LogInformation("Обновляем сетку ролей {ProjectRolesListId} (проект {ProjectId})", modelId.ProjectRolesListId, modelId.ProjectId);

        var entity = await projectPropsService.ChangeProjectProperties(
            modelId.ProjectId,
            Permission.CanManageClaims,
            ProjectActiveRequirement.AllowBlocked, // сетки ролей не восстанавливают (ADR023)
            model,
            ctx =>
            {
                var (entity, _) = ctx.GetProjectRolesListForChange(modelId);
                ValidateGroupsViewMode(ctx.Request, ctx.ProjectInfo);
                UpdateEntity(entity, ctx.Request);
                MarkFieldsUsed(ctx.Project, ctx.Request);
                return entity;
            });

        logger.LogInformation("Обновлена сетка ролей {ProjectRolesListId} с именем {Name}", entity.ProjectRolesListId, model.Name);

        return ToDomain(entity);
    }

    public async Task RemoveAsync(ProjectRolesListIdentification id)
    {
        await projectPropsService.ChangeProjectProperties(
            id.ProjectId,
            Permission.CanManageClaims,
            ProjectActiveRequirement.AllowBlocked, // сетки ролей не восстанавливают (ADR023)
            id,
            ctx =>
            {
                var (entity, _) = ctx.GetProjectRolesListForChange(ctx.Request);

                if (ctx.Project.Details.DefaultProjectRolesListId == entity.ProjectRolesListId)
                {
                    throw new InvalidOperationException("Нельзя удалить сетку ролей по умолчанию");
                }

                logger.LogInformation("Удаляем сетку ролей {ProjectRolesListId} (проект {ProjectId}) с именем {Name}",
                    entity.ProjectRolesListId, entity.ProjectId, entity.Name);

                ctx.RemovePermanently(entity);
            });

        logger.LogInformation("Удалена сетка ролей {ProjectRolesListId}", id.ProjectRolesListId);
    }

    public async Task SetDefaultAsync(ProjectRolesListIdentification id)
    {
        await projectPropsService.ChangeProjectProperties(
            id.ProjectId,
            Permission.CanManageClaims,
            ProjectActiveRequirement.AllowBlocked, // сетки ролей не восстанавливают (ADR023)
            id,
            ctx =>
            {
                var (entity, _) = ctx.GetProjectRolesListForChange(ctx.Request);

                logger.LogInformation("Делаем сетку ролей {ProjectRolesListId} (проект {ProjectId}) сеткой по умолчанию",
                    entity.ProjectRolesListId, entity.ProjectId);

                ctx.Project.Details.DefaultProjectRolesListId = entity.ProjectRolesListId;
            });
    }

    public async Task<ProjectRolesList> GetByIdAsync(ProjectRolesListIdentification id)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(id.ProjectId);
        projectInfo.RequestMasterAccess(currentUserAccessor, Permission.CanManageClaims);
        return projectInfo.GetRolesListById(id);
    }

    private static DataModel.ProjectRolesList CreateEntity(ProjectRolesList model)
    {
        return new DataModel.ProjectRolesList
        {
            ProjectId = model.ProjectRolesListId!.ProjectId.Value,
        };
    }

    private static void UpdateEntity(DataModel.ProjectRolesList entity, ProjectRolesList model)
    {
        entity.Name = model.Name;
        entity.CharacterGroupId = model.CharacterGroupId?.CharacterGroupId;
        entity.PublicMode = model.PublicMode;
        entity.FieldIds = model.Fields.Select(f => f.ProjectFieldId).ToArray();
        entity.ContactsColumn = model.ContactsColumn;
        entity.GroupsColumn = model.GroupsColumn;
        entity.GroupsViewMode = model.GroupsViewMode;
        entity.ShowRolesFilter = model.ShowRolesFilter;
        entity.PlayerAvatar = model.PlayerAvatar;
    }

    /// <summary>
    /// Поле, попавшее в сетку, больше нельзя удалить окончательно — только выключить (#6407). Выключенное
    /// поле сетка продолжает показывать с предупреждением мастеру, пока его не уберут из настроек.
    /// </summary>
    private static void MarkFieldsUsed(DataModel.Project project, ProjectRolesList model)
    {
        var fieldIds = model.Fields.Select(f => f.ProjectFieldId).ToHashSet();
        foreach (var field in project.ProjectFields.Where(f => fieldIds.Contains(f.ProjectFieldId)))
        {
            field.WasEverUsed = true;
        }
    }

    private static ProjectRolesList ToDomain(DataModel.ProjectRolesList entity)
    {
        var projectId = new ProjectIdentification(entity.ProjectId);
        var fields = entity.FieldIds
            .Select(fieldId => new ProjectFieldIdentification(projectId, fieldId))
            .ToList();

        return new ProjectRolesList(
            ProjectRolesListId: new ProjectRolesListIdentification(projectId, entity.ProjectRolesListId),
            Name: entity.Name,
            CharacterGroupId: entity.CharacterGroupId.HasValue
                ? new CharacterGroupIdentification(projectId, entity.CharacterGroupId.Value)
                : null,
            PublicMode: entity.PublicMode,
            Fields: fields,
            ContactsColumn: entity.ContactsColumn,
            GroupsColumn: entity.GroupsColumn,
            GroupsViewMode: entity.GroupsViewMode,
            ShowRolesFilter: entity.ShowRolesFilter,
            PlayerAvatar: entity.PlayerAvatar
        );
    }

    private static void ValidateGroupsViewMode(ProjectRolesList model, ProjectInfo projectInfo)
    {
        if (model.GroupsViewMode == RolesGridGroupsViewMode.None || model.CharacterGroupId is not { } groupId)
        {
            return;
        }

        var group = projectInfo.GetGroupById(groupId.CharacterGroupId);
        if (group.GroupType == CharacterGroupType.SpecialToValue)
        {
            throw new InvalidOperationException(
                "Нельзя показывать группы для спец-группы-значения. Выберите обычную или корневую группу.");
        }
    }
}
