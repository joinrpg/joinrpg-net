using System.Data.Entity;
using System.Linq.Expressions;
using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Services.Interfaces.Notification;

namespace JoinRpg.Services.Impl;

internal class PlotServiceImpl(IUnitOfWork unitOfWork,
    IMassProjectEmailService massProjectEmailService,
    ICurrentUserAccessor currentUserAccessor,
    IProjectMetadataRepository projectMetadataRepository) : DbServiceImplBase(unitOfWork, currentUserAccessor), IPlotService
{
    /// <summary>
    /// Проверяет мастерский доступ к сюжетам проекта по снимку метаданных.
    /// </summary>
    /// <remarks>
    /// Права берутся из <see cref="ProjectInfo"/>, а не из навигации <c>folder.Project.ProjectAcls</c>:
    /// у сущности проекта, поднятой через <c>UnitOfWork</c>, ACL не загружены, и легаси-проверка
    /// стоила ленивой догрузки <c>ProjectAcls</c> на каждом маршруте сюжетов (#4989, #4670).
    /// Метаданные на запрос уже загружены — за <see cref="IProjectMetadataRepository"/> в Portal
    /// стоит кеш запроса.
    /// </remarks>
    private async Task RequestMasterAccessAsync(ProjectIdentification projectId, Permission permission = Permission.CanManagePlots)
        => _ = (await projectMetadataRepository.GetProjectMetadata(projectId))
            .RequestMasterAccess(currentUserAccessor, permission)
            .EnsureProjectActive();

    public async Task<PlotFolderIdentification> CreatePlotFolder(ProjectIdentification projectId, string masterTitle, string todo, string? summary)
    {
        if (masterTitle == null)
        {
            throw new ArgumentNullException(nameof(masterTitle));
        }

        await RequestMasterAccessAsync(projectId);

        var startTimeUtc = DateTime.UtcNow;
        var plotFolder = new PlotFolder
        {
            CreatedDateTime = startTimeUtc,
            ModifiedDateTime = startTimeUtc,
            ProjectId = projectId,
            MasterTitle = Required(masterTitle.RemoveTagNames()),
            TodoField = todo,
            MasterSummary = MarkdownDbValue.FromOptional(summary),
            IsActive = true,
        };

        _ = await AssignTagList(plotFolder.PlotTags, masterTitle.ExtractTagNames());

        // Папка добавляется в свой DbSet, а не в project.PlotFolders: обращение к коллекции
        // проекта тянуло бы все его папки сюжетов отдельным запросом (#4989).
        _ = UnitOfWork.GetDbSet<PlotFolder>().Add(plotFolder);
        await UnitOfWork.SaveChangesAsync();

        return new PlotFolderIdentification(projectId, plotFolder.PlotFolderId);
    }

    /// <summary>
    /// Папка сюжета вместе со связями, которые правит операция.
    /// </summary>
    /// <remarks>
    /// Отдельный запрос, а не <c>LoadProjectSubEntityAsync</c>: тот поднимает сущность через
    /// <c>Find</c>, куда <c>Include</c> не поставить, и связи приезжали ленивой догрузкой (#4989).
    /// </remarks>
    private async Task<PlotFolder> LoadFolderAsync(
        PlotFolderIdentification plotFolderId,
        params Expression<Func<PlotFolder, object>>[] includes)
    {
        var query = UnitOfWork.GetDbSet<PlotFolder>().AsQueryable();
        foreach (var include in includes)
        {
            query = query.Include(include);
        }

        return await query.SingleOrDefaultAsync(folder =>
                folder.ProjectId == plotFolderId.ProjectId.Value
                && folder.PlotFolderId == plotFolderId.PlotFolderId)
            ?? throw new JoinRpgEntityNotFoundException(plotFolderId.PlotFolderId, nameof(PlotFolder));
    }

    /// <returns>Изменился ли набор тегов.</returns>
    private async Task<bool> AssignTagList(ICollection<ProjectItemTag> presentTags, IEnumerable<string> tagNames)
    {
        var currentTags = new List<ProjectItemTag>(presentTags);
        var tagObjects = new List<ProjectItemTag>();

        foreach (var tagName in tagNames)
        {
            tagObjects.Add(
              currentTags.SingleOrDefault(tag => tag.TagName == tagName) ??
              await UnitOfWork.GetDbSet<ProjectItemTag>().FirstOrDefaultAsync(pit => pit.TagName == tagName) ??
              new ProjectItemTag() { TagName = tagName });
        }

        presentTags.AssignLinksList(tagObjects);
        return !currentTags.ToHashSet().SetEquals(tagObjects);
    }

    public async Task UpdatePlotFolder(PlotFolderIdentification plotFolderId, PlotFolderChanges changes)
    {
        await RequestMasterAccessAsync(plotFolderId.ProjectId);

        if (changes.IsEmpty)
        {
            //TODO[Localize]
            throw new JoinValidationException("Не указано, что изменить в сюжете: передайте название, теги, краткое содержание или TODO.");
        }

        // Все проверки — до загрузки: отказ не должен оставить сущность изменённой наполовину.
        var title = changes.Title is null ? null : ValidatePlotTitle(changes.Title);
        var tags = changes.Tags is null ? null : PlotTagNormalizer.Normalize(changes.Tags);

        var folder = await LoadFolderAsync(plotFolderId, f => f.PlotTags);

        var changed = false;

        if (!folder.IsActive)
        {
            if (!changes.RestoreDeleted)
            {
                throw new JoinRpgEntityNotFoundException(plotFolderId.PlotFolderId, nameof(PlotFolder));
            }
            folder.IsActive = true;
            changed = true;
        }

        if (title is not null && title != folder.MasterTitle)
        {
            folder.MasterTitle = title;
            changed = true;
        }

        if (tags is not null)
        {
            changed |= await AssignTagList(folder.PlotTags, tags);
        }

        if (changes.Summary is not null)
        {
            var summary = MarkdownDbValue.FromOptional(changes.Summary);
            if (summary != MarkdownDbValue.FromOptional(folder.MasterSummary?.Contents))
            {
                folder.MasterSummary = summary;
                changed = true;
            }
        }

        // В старых сюжетах пустое TODO может лежать в базе как null.
        if (changes.Todo?.Trim() is { } todo && todo != (folder.TodoField ?? "").Trim())
        {
            folder.TodoField = todo;
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        folder.ModifiedDateTime = Now;
        await UnitOfWork.SaveChangesAsync();
    }

    private static string ValidatePlotTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            //TODO[Localize]
            throw new FieldRequiredException("Название", "Название сюжета не может быть пустым.");
        }

        return title.Trim();
    }

    public async Task<PlotVersionIdentification> CreatePlotElement(PlotFolderIdentification plotFolderId, string content, string todoField,
      IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, PlotElementType elementType, bool isMasterOnly,
      ProjectRolesListIdentification? projectRolesListId = null)
    {
        await RequestMasterAccessAsync(plotFolderId.ProjectId, Permission.None);

        var rolesListId = await ValidateRolesListRef(plotFolderId.ProjectId, elementType, projectRolesListId);

        var folder = await LoadProjectSubEntityAsync<PlotFolder>(plotFolderId);

        if (isMasterOnly)
        {
            targetGroups = [];
            targetChars = [];
        }

        var now = DateTime.UtcNow;
        var characterGroups = await LoadTargetGroups(plotFolderId.ProjectId, targetGroups);
        var plotElement = new PlotElement()
        {
            CreatedDateTime = now,
            ModifiedDateTime = now,
            IsActive = true,
            IsCompleted = false,
            ProjectId = plotFolderId.ProjectId,
            PlotFolderId = plotFolderId,
            TargetGroups = characterGroups,
            TargetCharacters = await LoadTargetCharacters(plotFolderId.ProjectId, targetChars),
            ElementType = elementType,
            IsMasterOnly = isMasterOnly,
            ProjectRolesListId = rolesListId,
        };

        plotElement.Texts.Add(new PlotElementTexts()
        {
            Content = new MarkdownDbValue(NormalizeElementText(content, elementType)),
            TodoField = todoField,
            Version = 0,
            ModifiedDateTime = now,
            AuthorUserId = CurrentUserId,
        });

        folder.ModifiedDateTime = now;

        _ = UnitOfWork.GetDbSet<PlotElement>().Add(plotElement);
        await UnitOfWork.SaveChangesAsync();
        return new PlotVersionIdentification(new PlotElementIdentification(plotFolderId, plotElement.PlotElementId), Version: 0);
    }

    public async Task DeleteFolder(int projectId, int plotFolderId)
    {
        await RequestMasterAccessAsync(new ProjectIdentification(projectId));

        var folder = await LoadFolderAsync(new PlotFolderIdentification(projectId, plotFolderId), f => f.Elements);

        _ = SmartDelete(folder);
        foreach (var element in folder.Elements)
        {
            element.IsActive = false;
            element.ModifiedDateTime = Now;
        }
        folder.ModifiedDateTime = Now;
        await UnitOfWork.SaveChangesAsync();
    }

    public async Task DeleteElement(PlotElementIdentification plotElementId)
    {
        var plotElement = await LoadElementForManage(plotElementId);

        _ = SmartDelete(plotElement);
        plotElement.ModifiedDateTime = DateTime.UtcNow;
        await UnitOfWork.SaveChangesAsync();
    }

    private async Task<bool> IsPlotEditorAsync(ProjectIdentification projectId)
        => (await projectMetadataRepository.GetProjectMetadata(projectId))
            .HasMasterAccess(currentUserAccessor, Permission.CanManagePlots);

    private async Task<PlotElement> LoadElement(PlotElementIdentification plotElementId)
    {
        await RequestMasterAccessAsync(plotElementId.ProjectId, Permission.None);
        return await LoadElementCore(plotElementId);
    }

    private async Task<PlotElement> LoadElementForManage(PlotElementIdentification plotElementId)
    {
        await RequestMasterAccessAsync(plotElementId.ProjectId);
        return await LoadElementCore(plotElementId);
    }

    /// <summary>
    /// Вводная со всем, что правят операции над ней: версии текста, таргеты и папка.
    /// </summary>
    /// <remarks>
    /// Раньше вводную достали из <c>folder.Elements</c> — то есть ленивой догрузкой всех вводных
    /// папки, а за ней по одной догрузке на версии, таргет-группы и таргет-персонажей. Запрос по
    /// обоим id проверяет принадлежность папке так же, как прежняя выборка из коллекции (#4989).
    /// </remarks>
    private async Task<PlotElement> LoadElementCore(PlotElementIdentification plotElementId)
        => await UnitOfWork.GetDbSet<PlotElement>()
            .Include(element => element.Texts)
            .Include(element => element.TargetGroups)
            .Include(element => element.TargetCharacters)
            .Include(element => element.PlotFolder)
            .SingleOrDefaultAsync(element =>
                element.ProjectId == plotElementId.ProjectId.Value
                && element.PlotFolderId == plotElementId.PlotFolderId.PlotFolderId
                && element.PlotElementId == plotElementId.PlotElementId)
            ?? throw new JoinRpgEntityNotFoundException(plotElementId.PlotElementId, nameof(PlotElement));

    public async Task EditPlotElement(PlotElementIdentification plotelementid, string contents,
      string todoField, IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, bool isMasterOnly,
      ProjectRolesListIdentification? projectRolesListId = null)
    {
        var plotElement = await LoadElement(plotelementid);

        if (plotElement.Published is not null && !await IsPlotEditorAsync(plotelementid.ProjectId))
        {
            // Привязка и сетка опубликованной вводной сразу меняют то, что видят игроки, — это право редактора сюжетов.
            //TODO[Localize]
            var state = plotElement.IsMasterOnly ? "Текст уже отмечен готовым" : "Вводная уже опубликована";
            throw new JoinValidationException($"{state}: без права редактора сюжетов в ней можно менять только текст и TODO. Скопируйте свои правки и обновите страницу.");
        }

        if (isMasterOnly)
        {
            targetGroups = [];
            targetChars = [];
        }

        if (plotElement.IsMasterOnly && !isMasterOnly)
        {
            // У мастерского текста Published значит «готов», а не «показан игрокам» (docs/plot-visibility.md).
            // Стал обычной вводной — игроки увидят его только после явной публикации.
            plotElement.IsCompleted = false;
            plotElement.Published = null;
        }
        plotElement.IsMasterOnly = isMasterOnly;
        // Ссылка на сетку не версифицируется: смена сетки у опубликованной вводной видна
        // игроку сразу, без перепубликации (ADR029).
        plotElement.ProjectRolesListId = await ValidateRolesListRef(
            new ProjectIdentification(plotElement.ProjectId), plotElement.ElementType, projectRolesListId);
        UpdateElementText(contents, todoField, plotElement);

        await UpdateElementTarget(targetGroups, targetChars, plotElement);

        UpdateElementMetadata(plotElement);
        await UnitOfWork.SaveChangesAsync();
    }

    private void UpdateElementMetadata(PlotElement plotElement)
    {
        plotElement.IsActive = true;
        plotElement.ModifiedDateTime = Now;
        plotElement.PlotFolder.ModifiedDateTime = Now;
    }

    /// <summary>
    /// Загружает группы, на которые нацелен сюжет, и убеждается, что все они есть в проекте.
    /// </summary>
    private async Task<IList<CharacterGroup>> LoadTargetGroups(ProjectIdentification projectId, IReadOnlyCollection<CharacterGroupIdentification> targetGroups)
    {
        // Репозиторий ищет группы в том проекте, который указан в их id, — чужие отсекаем сами.
        var foreign = targetGroups.Where(g => g.ProjectId != projectId).ToArray();
        if (foreign.Length != 0)
        {
            throw new CharacterGroupsNotFoundException(projectId, foreign);
        }

        var characterGroups = await ProjectRepository.LoadGroups(targetGroups);

        var loadedIds = characterGroups.Select(cg => cg.CharacterGroupId).ToHashSet();
        var missing = targetGroups.Distinct().Where(g => !loadedIds.Contains(g.CharacterGroupId)).ToArray();
        if (missing.Length != 0)
        {
            throw new CharacterGroupsNotFoundException(projectId, missing);
        }
        return characterGroups;
    }

    /// <summary>
    /// Загружает персонажей, на которых нацелен сюжет, и убеждается, что все они есть в проекте.
    /// </summary>
    private async Task<ICollection<Character>> LoadTargetCharacters(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> targetChars)
    {
        var foreign = targetChars.Where(c => c.ProjectId != projectId).Select(c => c.CharacterId).ToArray();
        if (foreign.Length != 0)
        {
            throw new JoinRpgEntityNotFoundException(foreign, nameof(Character));
        }
        return await ValidateCharactersList(targetChars);
    }

    private async Task UpdateElementTarget(IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, PlotElement plotElement)
    {
        var characterGroups = await LoadTargetGroups(new ProjectIdentification(plotElement.ProjectId), targetGroups);
        plotElement.TargetGroups.AssignLinksList(characterGroups);
        plotElement.TargetCharacters.AssignLinksList(await LoadTargetCharacters(new ProjectIdentification(plotElement.ProjectId), targetChars));
    }

    /// <summary>
    /// Проверяет ссылку на сетку ролей у вводной (ADR029): обязательна для RoleGrid,
    /// запрещена для остальных типов, сетка должна существовать в этом же проекте.
    /// Возвращает готовое к сохранению значение колонки.
    /// </summary>
    private async Task<int?> ValidateRolesListRef(ProjectIdentification projectId, PlotElementType elementType, ProjectRolesListIdentification? rolesListId)
    {
        if (elementType != PlotElementType.RoleGrid)
        {
            if (rolesListId is not null)
            {
                //TODO[Localize]
                throw new JoinValidationException("Сетку ролей можно выбрать только у вводной-сетки.");
            }
            return null;
        }

        if (rolesListId is null)
        {
            //TODO[Localize]
            throw new JoinValidationException("Для вводной-сетки выберите сетку ролей.");
        }

        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        if (rolesListId.ProjectId != projectId || projectInfo.GetRolesListByIdOrDefault(rolesListId) is null)
        {
            //TODO[Localize]
            throw new JoinValidationException($"Сетка ролей не найдена (проект {projectId}, сетка {rolesListId.ProjectRolesListId}).");
        }

        return rolesListId.ProjectRolesListId;
    }

    /// <summary>
    /// Текст вводной обязателен и хранится без пробелов по краям. У вводной-сетки текста нет: содержимое —
    /// сама сетка ролей (ADR029), поэтому он всегда пустой, что бы ни пришло из формы.
    /// </summary>
    private static string NormalizeElementText(string? contents, PlotElementType elementType)
        //TODO[Localize]
        => elementType == PlotElementType.RoleGrid ? "" : Required(contents, "Текст");

    private void UpdateElementText(string? contents, string todoField, PlotElement plotElement)
    {
        contents = NormalizeElementText(contents, plotElement.ElementType);

        // Старые версии могли сохраниться с пробелами по краям: разница только в них — не правка,
        // иначе сохранение без изменений создало бы лишнюю версию и сбросило IsCompleted.
        // То же с TODO: пустое поле приходит из формы как null, а в базе может лежать "".
        if ((plotElement.LastVersion().Content.Contents ?? "").Trim() == contents &&
            (plotElement.LastVersion().TodoField ?? "") == (todoField ?? ""))
        {
            return;
        }

        var text = new PlotElementTexts()
        {
            Content = new MarkdownDbValue(contents),
            TodoField = todoField ?? "",
            Version = plotElement.Texts.Select(t => t.Version).Max() + 1,
            PlotElementId = plotElement.PlotElementId,
            ModifiedDateTime = Now,
            AuthorUserId = CurrentUserId,
        };
        plotElement.Texts.Add(text);
        plotElement.IsCompleted = false;
    }

    public async Task EditPlotElementText(PlotElementIdentification plotelementid, string contents, string todoField)
    {
        var plotElement = await LoadElement(plotelementid);

        if (!plotElement.IsActive && plotElement.Published is not null && !await IsPlotEditorAsync(plotelementid.ProjectId))
        {
            // Сохранение восстанавливает вводную, и опубликованная версия снова стала бы видна игрокам.
            //TODO[Localize]
            throw new JoinValidationException("Вводная удалена, а до этого была опубликована. Восстановить её может только редактор сюжетов.");
        }

        UpdateElementText(contents, todoField, plotElement);

        UpdateElementMetadata(plotElement);
        await UnitOfWork.SaveChangesAsync();
    }

    private List<Claim> GetClaimsFromGroups(IEnumerable<CharacterGroup> groups)
    {
        var claims = new List<Claim>();

        void InternalGetUsersFromGroups(IEnumerable<CharacterGroup> src)
        {
            foreach (var g in src)
            {
                claims.AddRange(g.Characters
                    .Select(c => c.ApprovedClaim)
                    .WhereNotNull()
                    );
                InternalGetUsersFromGroups(g.ChildGroups);
            }
        }

        InternalGetUsersFromGroups(groups);
        return claims;
    }

    public async Task PublishElementVersion(PlotVersionIdentification version, bool sendNotification, string? commentText)
    {
        // Publishing
        var plotElement = await LoadElementForManage(version.PlotElementId);

        plotElement.IsCompleted = true;
        plotElement.Published = version.Version;
        UpdateElementMetadata(plotElement);
        await UnitOfWork.SaveChangesAsync();

        if (plotElement.IsCompleted && sendNotification)
        {
            // Preparing list of users to send notification to
            List<Claim> claims = GetClaimsFromGroups(plotElement.TargetGroups);
            claims.AddRange(plotElement.TargetCharacters
                .Select(c => c.ApprovedClaim)
                            .WhereNotNull());

            //TODO[Localize]
            var emailBody = plotElement.ElementType == PlotElementType.RoleGrid
                ? await BuildRoleGridEmailBody(plotElement, commentText)
                : commentText ?? "";

            await massProjectEmailService.PlotEmail([.. claims.Select(c => c.GetId())], new MarkdownDbValue(emailBody), plotElement.GetId());
        }
    }

    /// <summary>
    /// Текст письма о публикации вводной-сетки: имя сетки, чтобы игрок понимал, что опубликовано
    /// (ADR029). Ссылка в шаблоне письма уже ведёт на карточку заявки, где сетка и отрисуется.
    /// </summary>
    private async Task<string> BuildRoleGridEmailBody(PlotElement plotElement, string? commentText)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(new ProjectIdentification(plotElement.ProjectId));
        var rolesListName = plotElement.ProjectRolesListId is { } rolesListId
            ? projectInfo.GetRolesListByIdOrDefault(new ProjectRolesListIdentification(projectInfo.ProjectId, rolesListId))?.Name
            : null;

        return string.IsNullOrWhiteSpace(commentText)
            ? $"Сетка ролей: {rolesListName ?? "сетка удалена"}"
            : $"Сетка ролей: {rolesListName ?? "сетка удалена"}\n\n{commentText}";
    }

    public async Task UnPublishElement(PlotElementIdentification plotElementId)
    {
        var plotElement = await LoadElementForManage(plotElementId);

        plotElement.IsCompleted = false;
        plotElement.Published = null;
        UpdateElementMetadata(plotElement);
        await UnitOfWork.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<PlotFolderIdentification>> ReorderPlots(PlotFolderIdentification plotFolderId, PlotFolderIdentification? afterPlotFolderId)
    {
        await RequestMasterAccessAsync(plotFolderId.ProjectId);

        var targetFolder = await LoadProjectSubEntityAsync<PlotFolder>(plotFolderId);

        var afterFolder = afterPlotFolderId is not null ? await LoadProjectSubEntityAsync<PlotFolder>(afterPlotFolderId) : null;

        var container = targetFolder.Project.GetPlotFoldersContainer().MoveAfter(targetFolder, afterFolder);
        targetFolder.Project.Details.PlotFoldersOrdering = container.GetStoredOrder();

        await UnitOfWork.SaveChangesAsync();

        return [.. container.OrderedItems.Select(f => new PlotFolderIdentification(f.ProjectId, f.PlotFolderId))];
    }

    public async Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotElements(PlotElementIdentification plotElementId, PlotElementIdentification? afterPlotElementId)
    {
        await RequestMasterAccessAsync(plotElementId.ProjectId);

        var targetFolder = await LoadProjectSubEntityAsync<PlotFolder>(plotElementId.PlotFolderId);

        var elementIds = targetFolder.Elements.Select(x => new PlotElementIdentification(x.ProjectId, x.PlotFolderId, x.PlotElementId)).ToList();

        targetFolder.ElementsOrdering = DomainMoveHelper.MoveAfter(plotElementId,
            afterPlotElementId,
            targetFolder.ElementsOrdering,
            elementIds,
            preserveOrder: false);

        await UnitOfWork.SaveChangesAsync();

        return [.. elementIds.OrderByStoredOrder(id => id.PlotElementId, targetFolder.ElementsOrdering, preserveOrder: false)];
    }

    public async Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotByChar(CharacterIdentification characterId, PlotElementIdentification targetId, PlotElementIdentification? afterId)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(characterId.ProjectId);

        var character = await CharactersRepository.GetCharacterAsync(characterId);

        _ = projectInfo.RequestMasterAccess(currentUserAccessor, Permission.CanManagePlots).EnsureProjectActive();

        var plotTarget = ToTarget(character, projectInfo);

        // Персональный порядок вводных охватывает и вводные-сетки (ADR029), иначе move-контрол
        // вводной-сетки на странице персонажа терял бы её из упорядочиваемого списка.
        var plots = await PlotRepository.GetPlotsBySpecification(
            new PlotSpecification(plotTarget, PlotVersionFilter.PublishedVersion, [PlotElementType.RegularPlot, PlotElementType.RoleGrid]));

        var elementIds = plots.Select(x => x.Id.PlotElementId).ToList();
        character.PlotElementOrderData = DomainMoveHelper.MoveAfter(targetId, afterId, character.PlotElementOrderData, elementIds, preserveOrder: true);

        await UnitOfWork.SaveChangesAsync();

        return [.. elementIds.OrderByStoredOrder(id => id.Id, character.PlotElementOrderData, preserveOrder: true)];
    }


    private static TargetsInfo ToTarget(Character character, ProjectInfo projectInfo)
    {
        return new TargetsInfo(
        [new(new(character.ProjectId, character.CharacterId), character.CharacterName)],
            [.. character.GetParentGroupsToTop(projectInfo).Select(x => new GroupTarget(x.Id, x.Name))]);
    }
}
