using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Helpers;
using LinqKit;

namespace JoinRpg.Dal.Impl.Repositories;

internal class PlotRepositoryImpl(MyDbContext ctx) : GameRepositoryImplBase(ctx), IPlotRepository
{

    public async Task<PlotElementDetailsDto?> GetPlotElementDetails(PlotElementIdentification elementId, int? version = null)
    {
        var row = await Ctx.Set<PlotElement>()
          .Where(e => e.PlotElementId == elementId.PlotElementId && e.ProjectId == elementId.ProjectId.Value)
          .ToRows(version)
          .SingleOrDefaultAsync();

        if (row is null)
        {
            return null;
        }

        if (!row.CurrentVersionExists)
        {
            throw new ArgumentOutOfRangeException(
                nameof(version),
                version,
                $"У вводной {elementId} нет версии {row.CurrentVersionNumber}");
        }

        return row.ToDto();
    }

    /// <remarks>
    /// Не через вариант с несколькими id: план запроса с <c>Contains</c> EF6 не кеширует, и каждая
    /// страница сюжета заново транслировала бы большую проекцию.
    /// </remarks>
    public async Task<PlotFolderDetailsDto?> GetPlotFolderDetails(PlotFolderIdentification plotFolderId)
        => (await FolderRows(pf => pf.PlotFolderId == plotFolderId.PlotFolderId && pf.ProjectId == plotFolderId.ProjectId.Value)
            .SingleOrDefaultAsync())?.ToDto();

    public async Task<IReadOnlyList<PlotElementDetailsDto>> GetPlotElementDetails(IReadOnlyCollection<PlotElementIdentification> elementIds)
    {
        if (elementIds.Count == 0)
        {
            return [];
        }

        var (projectId, ids) = elementIds.ToIntListSameProject();

        var elements = (await Ctx.Set<PlotElement>()
                .Where(e => ids.Contains(e.PlotElementId) && e.ProjectId == projectId.Value)
                .ToRows()
                .ToListAsync())
            .Select(row => row.ToDto())
            .ToDictionary(element => element.Id);

        // Заодно отсекает вводную, которую запросили с чужим сюжетом.
        return [.. elementIds.Distinct().Where(elements.ContainsKey).Select(id => elements[id])];
    }

    public async Task<IReadOnlyList<PlotElementDetailsDto>> GetPlotElementDetails(IReadOnlyCollection<PlotVersionIdentification> versionIds)
    {
        if (versionIds.Count == 0)
        {
            return [];
        }

        var projectId = versionIds.EnsureSameProject().First().ProjectId.Value;
        var predicate = PredicateBuilder.New<PlotElementTexts>(false);
        foreach (var versionId in versionIds)
        {
            var (elementId, version) = (versionId.PlotElementId.PlotElementId, versionId.Version);
            predicate = predicate.Or(text => text.PlotElementId == elementId && text.Version == version);
        }
        Expression<Func<PlotElementTexts, bool>> filter = predicate;

        var elements = (await Ctx.Set<PlotElementTexts>()
                .AsExpandable()
                .Where(text => text.PlotElement.ProjectId == projectId)
                .Where(filter)
                .ToRows()
                .ToListAsync())
            .Select(row => row.ToDto())
            .ToDictionary(element => new PlotVersionIdentification(element.Id, element.CurrentVersion.Version));

        // Заодно отсекает вводную, которую запросили с чужим сюжетом.
        return [.. versionIds.Distinct().Where(elements.ContainsKey).Select(id => elements[id])];
    }

    public async Task<IReadOnlyList<PlotFolderDetailsDto>> GetPlotFolderDetails(IReadOnlyCollection<PlotFolderIdentification> plotFolderIds)
    {
        if (plotFolderIds.Count == 0)
        {
            return [];
        }

        var (projectId, folderIds) = plotFolderIds.ToIntListSameProject();

        var folders = (await FolderRows(pf => folderIds.Contains(pf.PlotFolderId) && pf.ProjectId == projectId.Value).ToListAsync())
            .Select(row => row.ToDto())
            .ToDictionary(folder => folder.Id);

        return [.. plotFolderIds.Distinct().Where(folders.ContainsKey).Select(id => folders[id])];
    }

    /// <summary>
    /// Отбирает папки сюжета вместе со вводными и отображаемой версией текста каждой вводной.
    /// </summary>
    /// <remarks>
    /// Проекция, а не загрузка EF-сущностей: страницам нужна только последняя версия текста плюс
    /// даты соседних, а история правок у крупных папок — основной объём данных. Через сущности так
    /// не выходит: <c>Include</c> в EF6 фильтровать нельзя.
    ///
    /// Вводные приходят вложенной проекцией через LinqKit: вызвать там обычный extension-метод
    /// нельзя — EF6 его не транслирует, страницы падали с 500, — а подстановка выражения
    /// <c>Invoke</c> на <c>AsExpandable</c>-запросе работает.
    /// </remarks>
    private IQueryable<PlotFolderRow> FolderRows(Expression<Func<PlotFolder, bool>> filter)
        => Ctx.Set<PlotFolder>()
          .AsExpandable()
          .Where(filter)
          .Select(pf => new PlotFolderRow
          {
              ProjectId = pf.ProjectId,
              PlotFolderId = pf.PlotFolderId,
              MasterTitle = pf.MasterTitle,
              TodoField = pf.TodoField,
              MasterSummary = pf.MasterSummary.Contents,
              IsActive = pf.IsActive,
              ElementsOrdering = pf.ElementsOrdering,
              Tags = pf.PlotTags.Select(tag => tag.TagName),
              Elements = pf.Elements.AsQueryable().Select(e => PlotElementRowQuery.RowSelector(null).Invoke(e)),
          });

    public async Task<IReadOnlyCollection<PlotElement>> GetDirectPlotsForCharacter(CharacterIdentification character)
    {
        return
          await Ctx.Set<PlotElement>()
            .Include(e => e.Texts)
            .Include(e => e.TargetCharacters)
            .Include(e => e.TargetGroups)
            .Where(e => e.TargetCharacters.Any(ch => ch.CharacterId == character.CharacterId))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<PlotFolderDetailsDto>> GetActivePlotFolders(ProjectIdentification projectId)
    {
        var folders = await FolderRows(pf => pf.IsActive && pf.ProjectId == projectId.Value).ToListAsync();

        return [.. folders.Select(row => row.ToDto())];
    }

    public Task<IReadOnlyList<PlotFolderListItemDto>> GetPlots(ProjectIdentification projectId)
        => LoadFolderList(pf => pf.ProjectId == projectId.Value);

    public Task<IReadOnlyList<PlotFolderListItemDto>> GetPlotsForTargets(ProjectIdentification projectId, TargetsInfo targets)
    {
        var targetPredicate = GetTargetPredicate(targets);

        return LoadFolderList(
            pf => pf.ProjectId == projectId.Value && pf.Elements.Any(e => targetPredicate.Invoke(e)));
    }

    public Task<IReadOnlyList<PlotFolderListItemDto>> GetPlotsByTag(ProjectIdentification projectId, string tagName)
        => LoadFolderList(pf => pf.ProjectId == projectId.Value && pf.PlotTags.Any(tag => tag.TagName == tagName));

    public async Task<IReadOnlyList<PlotFolderHeaderDto>> GetPlotFolderHeaders(ProjectIdentification projectId)
    {
        var rows = await Ctx.Set<PlotFolder>()
            .Where(pf => pf.ProjectId == projectId.Value)
            .Select(pf => new { pf.PlotFolderId, pf.MasterTitle })
            .ToListAsync();

        return [.. rows.Select(row => new PlotFolderHeaderDto(new PlotFolderIdentification(projectId, row.PlotFolderId), row.MasterTitle))];
    }

    /// <summary>
    /// Отбирает папки одного проекта для списка сюжетов — одним запросом и в порядке, заданном мастерами.
    /// </summary>
    /// <remarks>
    /// Сами вводные не выбираются: списку нужны только их количества, и считает их база.
    ///
    /// Сортировка — <see cref="VirtualOrderContainerFacade"/>, а не <c>OrderByStoredOrder</c>: папки,
    /// которых ещё нет в сохранённом порядке (только что созданные), первый ставит в конец списка,
    /// а второй — в начало. Перестановка (<c>ReorderPlots</c>) работает с тем же контейнером.
    /// </remarks>
    private async Task<IReadOnlyList<PlotFolderListItemDto>> LoadFolderList(Expression<Func<PlotFolder, bool>> filter)
    {
        var rows = await Ctx.Set<PlotFolder>()
          .AsExpandable()
          .Where(filter)
          .Select(pf => new PlotFolderListRow
          {
              ProjectId = pf.ProjectId,
              PlotFolderId = pf.PlotFolderId,
              MasterTitle = pf.MasterTitle,
              TodoField = pf.TodoField,
              MasterSummary = pf.MasterSummary.Contents,
              IsActive = pf.IsActive,
              Tags = pf.PlotTags.Select(tag => tag.TagName),
              ActiveElementsCount = pf.Elements.Count(e => e.IsActive),
              ElementsVisibleToAllCount = pf.Elements.Count(
                  e => e.IsActive && (e.IsMasterOnly || e.Published == e.Texts.Max(t => (int?)t.Version))),
              HasIncompleteElements = pf.Elements.Any(e => e.IsActive && !e.IsCompleted),
              FoldersOrdering = pf.Project.Details.PlotFoldersOrdering,
          })
          .ToListAsync();

        // Порядок хранится в проекте, поэтому у всех строк он одинаковый.
        var ordering = rows.FirstOrDefault()?.FoldersOrdering;

        return [.. VirtualOrderContainerFacade.Create(rows, ordering).OrderedItems.Select(row => row.ToDto())];
    }

    public async Task<IReadOnlyCollection<PlotTextDto>> GetPlotsBySpecification(PlotSpecification plotSpecification)
    {
        Expression<Func<PlotElement, bool>> targetPredicate = GetTargetPredicate(plotSpecification.Targets);

        // Массив примитивов, а не IEnumerable по enum: EF6 надёжно транслирует Contains такой
        // коллекции в IN(...).
        var elementTypes = plotSpecification.ElementTypes.ToArray();

        var dataset = Ctx.Set<PlotElementTexts>()
            .Include(e => e.PlotElement.TargetCharacters)
            .Include(e => e.PlotElement.TargetGroups)
            .Include(e => e.PlotElement.PlotFolder);

        var query = from text in dataset.AsExpandable()
                    let element = text.PlotElement
                    where element.IsActive && elementTypes.Contains(element.ElementType) && !element.IsMasterOnly
                    where
                      targetPredicate.Invoke(element)
                    let maxVersion = element.Texts.Max(t => t.Version)
                    select new
                    {
                        PlotElement = element,
                        Text = text,
                        Latest = text.Version == maxVersion,
                        Published = element.Published == text.Version,
                        HasPublished = element.Published != null,
                        PublishedVersion = element.Published,
                        Completed = element.Published == maxVersion,
                        element.ProjectId,
                        element.PlotFolderId,
                        element.PlotElementId,
                        text.Version,
                        element.IsActive,
                        element.TargetGroups,
                        element.TargetCharacters,
                    };

        var resultQuery = plotSpecification.VersionFilter switch
        {
            PlotVersionFilter.PublishedVersion => query.Where(x => x.Published),
            PlotVersionFilter.LatestVersion => query.Where(x => x.Latest),
            _ => throw new NotImplementedException(),
        };
        var result = await resultQuery.ToListAsync();


        if (result.Count == 0)
        {
            return [];
        }

        var typedResult = result
            .Select(r => new PlotTextDto()
            {
                Completed = r.Completed,
                HasPublished = r.HasPublished,
                PublishedVersion = r.PublishedVersion,
                Id = new PlotVersionIdentification(r.ProjectId, r.PlotFolderId, r.PlotElementId, r.Version),
                Latest = r.Latest,
                Published = r.Published,
                Content = r.Text.Content,
                TodoField = r.Text.TodoField,
                IsActive = r.IsActive,
                ElementType = r.PlotElement.ElementType,
                RolesListId = ProjectRolesListIdentification.FromOptional(r.ProjectId, r.PlotElement.ProjectRolesListId),
                Target = new TargetsInfo(
                    [.. r.TargetCharacters.Select(x => new CharacterTarget(x.GetId(), x.CharacterName))],
                    [.. r.TargetGroups.Select(x => new GroupTarget(x.GetId(), x.CharacterGroupName))])
            }
            ).ToArray();

        // Загружаем порядок
        var projectId = typedResult.First().Id.ProjectId;
        var folderOrdering = await Ctx.Set<Project>().Where(p => p.ProjectId == projectId).Select(p => p.Details.PlotFoldersOrdering).SingleAsync();
        var elementOrderingDict = await Ctx.Set<PlotFolder>().Where(p => p.ProjectId == projectId)
            .ToDictionaryAsync(x => x.PlotFolderId, x => x.ElementsOrdering);

        return [..
            typedResult
            .GroupBy(e => e.Id.PlotFolderId.PlotFolderId)
            .OrderByStoredOrder(e => e.Key, folderOrdering)
            .SelectMany(f => f.OrderByStoredOrder(e => e.Id.PlotElementId.PlotElementId, elementOrderingDict[f.Key]))
            ];
    }

    public async Task<IReadOnlyList<PlotElementIdentification>> FindActiveElements(
        ProjectIdentification projectId,
        IReadOnlyCollection<string> words,
        IReadOnlyCollection<string> anyOfInText)
    {
        var predicate = PredicateBuilder.New<PlotElementMatchRow>(true);
        foreach (var word in words)
        {
            // Collation базы регистр не различает, а е и ё — различает.
            predicate = predicate.And(row => row.Content!.Replace("ё", "е").Contains(word) || row.Todo!.Replace("ё", "е").Contains(word));
        }
        if (anyOfInText.Count > 0)
        {
            var anyOf = PredicateBuilder.New<PlotElementMatchRow>(false);
            foreach (var substring in anyOfInText)
            {
                anyOf = anyOf.Or(row => row.Content!.Contains(substring));
            }
            predicate = predicate.And(anyOf);
        }
        Expression<Func<PlotElementMatchRow, bool>> filter = predicate;

        var found = await Ctx.Set<PlotElementTexts>()
            .AsExpandable()
            .Where(t => t.PlotElement.ProjectId == projectId.Value && t.PlotElement.IsActive && t.PlotElement.PlotFolder.IsActive)
            .Where(t => t.Version == t.PlotElement.Texts.Max(other => other.Version))
            .Select(t => new PlotElementMatchRow
            {
                PlotFolderId = t.PlotElement.PlotFolderId,
                PlotElementId = t.PlotElementId,
                Content = t.Content.Contents,
                Todo = t.TodoField,
            })
            .Where(filter)
            .Select(row => new { row.PlotFolderId, row.PlotElementId })
            .ToListAsync();

        if (found.Count == 0)
        {
            return [];
        }

        var folderIds = found.Select(row => row.PlotFolderId).Distinct().ToArray();
        var folders = await Ctx.Set<PlotFolder>()
            .Where(pf => folderIds.Contains(pf.PlotFolderId))
            .Select(pf => new PlotFolderOrderRow
            {
                PlotFolderId = pf.PlotFolderId,
                ElementsOrdering = pf.ElementsOrdering,
                FoldersOrdering = pf.Project.Details.PlotFoldersOrdering,
            })
            .ToListAsync();
        var elements = found.ToLookup(
            row => row.PlotFolderId,
            row => new PlotElementMatchRow { PlotFolderId = row.PlotFolderId, PlotElementId = row.PlotElementId });

        // Порядок сюжетов — тем же контейнером, что в LoadFolderList.
        return [.. VirtualOrderContainerFacade.Create(folders, folders[0].FoldersOrdering).OrderedItems
            .SelectMany(folder => elements[folder.PlotFolderId].OrderByStoredOrder(folder.ElementsOrdering))
            .Select(row => new PlotElementIdentification(projectId.Value, row.PlotFolderId, row.PlotElementId))];
    }

    private static Expression<Func<PlotElement, bool>> GetTargetPredicate(TargetsInfo targets)
    {
        List<int> charIds = [.. targets.CharacterTargets.Select(x => x.CharacterId.CharacterId)];
        List<int> groupIds = [.. targets.GroupTargets.Select(x => x.CharacterGroupId.CharacterGroupId)];

        return element => element.TargetCharacters.Any(ch => charIds.Contains(ch.CharacterId)) ||
                          element.TargetGroups.Any(g => groupIds.Contains(g.CharacterGroupId));
    }
}
