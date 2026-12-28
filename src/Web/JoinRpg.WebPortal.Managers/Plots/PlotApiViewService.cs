using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Interfaces;
using JoinRpg.Markdown;
using JoinRpg.Services.Interfaces;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Plots;

internal class PlotApiViewService(
    IPlotRepository plotRepository,
    ICharacterInfoRepository characterInfoRepository,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor,
    IPlotService plotService
        ) : IPlotApiViewService
{
    /// <summary>Директивы, которые ссылаются на одного персонажа.</summary>
    private static readonly string[] characterDirectives = ["%персонаж", "%контакты"];

    /// <summary>Директивы, которые ссылаются на группу.</summary>
    private static readonly string[] groupDirectives = ["%группа", "%список"];

    public async Task<PlotSearchResult> SearchPlots(
        ProjectIdentification projectId,
        string? query = null,
        PlotStatusFilterEnum status = PlotStatusFilterEnum.Any,
        PlotFolderIdentification? after = null)
    {
        _ = await GetProjectForMaster(projectId);

        string[] words = [.. PlotTextSearch.SplitWords(query)
            .Select(word => word.TrimStart('#'))
            .Where(word => word.Length > 0)];

        var page = TakePage(
            await plotRepository.GetPlots(projectId),
            plot => plot.IsActive && MatchesStatus(plot, status) && MatchesWords(plot, words),
            after);

        return new PlotSearchResult
        {
            TotalCount = page.TotalCount,
            HasMore = page.HasMore,
            Plots = [.. page.Plots.Select(ToSearchItem)],
        };
    }

    public async Task<PlotsForTarget> GetPlotsForTarget(CharacterIdentification characterId, PlotFolderIdentification? after = null)
    {
        _ = await GetProjectForMaster(characterId.ProjectId);

        var character = await characterInfoRepository.GetCharacterInfoOrDefault(characterId)
            ?? throw new JoinRpgEntityNotFoundException(characterId.CharacterId, "Character");

        return await LoadPlotsForTarget(
            characterId.ProjectId,
            new TargetsInfo(character),
            text => text.Target.CharacterTargets.Any(target => target.CharacterId == characterId),
            after);
    }

    public async Task<PlotsForTarget> GetPlotsForTarget(CharacterGroupIdentification characterGroupId, PlotFolderIdentification? after = null)
    {
        var projectInfo = await GetProjectForMaster(characterGroupId.ProjectId);

        if (!projectInfo.GroupTree.Contains(characterGroupId))
        {
            throw new JoinRpgEntityNotFoundException(characterGroupId.CharacterGroupId, "CharacterGroup");
        }

        var groups = projectInfo.GroupTree.GetParentGroupIdsIncludingThis([characterGroupId]).Select(projectInfo.GroupTree.GetGroupById);

        return await LoadPlotsForTarget(
            characterGroupId.ProjectId,
            new TargetsInfo([], [.. groups.Select(group => new GroupTarget(group.Id, group.Name))]),
            text => text.Target.GroupTargets.Any(target => target.CharacterGroupId == characterGroupId),
            after);
    }

    private async Task<PlotsForTarget> LoadPlotsForTarget(
        ProjectIdentification projectId,
        TargetsInfo targets,
        Func<PlotTextDto, bool> isDirect,
        PlotFolderIdentification? after)
    {
        var elements = (await plotRepository.GetPlotsBySpecification(
                new PlotSpecification(targets, PlotVersionFilter.LatestVersion, Enum.GetValues<PlotElementType>())))
            .ToLookup(text => text.Id.PlotElementId.PlotFolderId);

        // GetPlotsForTargets находит и удалённые сюжеты, и те, где адресату осталась только удалённая вводная.
        var page = TakePage(
            await plotRepository.GetPlotsForTargets(projectId, targets),
            plot => plot.IsActive && elements.Contains(plot.Id),
            after);

        return new PlotsForTarget
        {
            TotalCount = page.TotalCount,
            HasMore = page.HasMore,
            Plots = [.. page.Plots.Select(plot => ToPlotForTarget(plot, elements[plot.Id], isDirect))],
        };
    }

    public async Task<PlotElementSearchResult> SearchPlotElements(
        ProjectIdentification projectId,
        string? query = null,
        CharacterIdentification? mentionedCharacterId = null,
        PlotElementIdentification? after = null)
    {
        _ = await GetProjectForMaster(projectId);

        if (query?.Length > IPlotApiViewService.MaxQueryLength)
        {
            throw new ArgumentException($"Запрос длиннее {IPlotApiViewService.MaxQueryLength} символов.", nameof(query));
        }
        var words = PlotTextSearch.SplitWords(query);
        if (words.Length == 0 && mentionedCharacterId is null)
        {
            throw new ArgumentException("Нужны слова или персонаж.", nameof(query));
        }
        // Каждое слово — ещё два LIKE по всем текстам проекта.
        if (words.Length > IPlotApiViewService.MaxQueryWords)
        {
            throw new ArgumentException($"В запросе больше {IPlotApiViewService.MaxQueryWords} разных слов.", nameof(query));
        }

        if (mentionedCharacterId is not null && await characterInfoRepository.GetCharacterInfoOrDefault(mentionedCharacterId) is null)
        {
            throw new JoinRpgEntityNotFoundException(mentionedCharacterId.CharacterId, "Character");
        }

        var found = await plotRepository.FindActiveElements(
            projectId,
            words,
            mentionedCharacterId is null
                ? []
                : [.. characterDirectives.Select(directive => $"{directive}{mentionedCharacterId.CharacterId}")]);

        Dictionary<PlotElementIdentification, PlotElementDetailsDto>? candidates = null;
        if (mentionedCharacterId is not null)
        {
            // База отбирает подстрокой, и %персонаж12 находит заодно %персонаж123. Точно разбирает
            // тот же парсер, которым тексты рендерятся на сайте.
            candidates = await LoadLastVersions(found);
            found = [.. found.Where(id => candidates.TryGetValue(id, out var element)
                && Mentions(element.CurrentVersion.Content, mentionedCharacterId))];
        }

        var start = 0;
        if (after is not null)
        {
            start = found.TakeWhile(id => id != after).Count() + 1;
            if (start > found.Count)
            {
                throw new JoinRpgEntityNotFoundException(after.PlotElementId, "PlotElement");
            }
        }

        PlotElementIdentification[] page = [.. found.Skip(start).Take(IPlotApiViewService.PageSize)];
        var elements = candidates ?? await LoadLastVersions(page);

        return new PlotElementSearchResult
        {
            TotalCount = found.Count,
            HasMore = found.Count > start + page.Length,
            Elements = [.. page.Where(elements.ContainsKey).Select(id => ToSearchItem(elements[id], words, mentionedCharacterId))],
        };
    }

    private async Task<Dictionary<PlotElementIdentification, PlotElementDetailsDto>> LoadLastVersions(
        IReadOnlyCollection<PlotElementIdentification> ids)
        => (await plotRepository.GetPlotElementDetails(ids)).ToDictionary(element => element.Id);

    private static bool Mentions(MarkdownString? text, CharacterIdentification characterId)
        => text.ExtractEntityLinks().Any(link => characterDirectives.Contains(link.Match) && link.Index == characterId.CharacterId);

    public async Task<IReadOnlyCollection<PlotInfo>> GetPlots(ProjectIdentification projectId, IReadOnlyCollection<int> plotFolderIds)
    {
        var projectInfo = await GetProjectForMaster(projectId);

        var plots = (await plotRepository.GetPlotFolderDetails(
                [.. plotFolderIds.Select(id => new PlotFolderIdentification(projectId, id))]))
            .Where(plot => plot.IsActive)
            .ToArray();

        var mentions = await LoadMentions(projectInfo,
            plots.SelectMany(plot => plot.Elements
                .Where(element => element.IsActive)
                .Select(element => element.CurrentVersion.Content)
                .Append(plot.MasterSummary)));

        return [.. plots.Select(plot => ToPlotInfo(plot, projectInfo, mentions))];
    }

    public async Task<IReadOnlyCollection<PlotElementInfo>> GetPlotElements(
        ProjectIdentification projectId,
        IReadOnlyCollection<PlotElementRequest> elements)
    {
        var projectInfo = await GetProjectForMaster(projectId);

        var requested = elements
            .Select(element => (Id: new PlotElementIdentification(projectId, element.PlotFolderId, element.PlotElementId), element.Version))
            .Distinct()
            .ToArray();

        PlotElementIdentification[] lastVersions = [.. requested.Where(element => element.Version is null).Select(element => element.Id)];
        PlotVersionIdentification[] exactVersions = [.. requested
            .Where(element => element.Version is not null)
            .Select(element => new PlotVersionIdentification(element.Id, element.Version!.Value))];

        var last = (await plotRepository.GetPlotElementDetails(lastVersions)).ToDictionary(element => element.Id);
        var exact = (await plotRepository.GetPlotElementDetails(exactVersions))
            .ToDictionary(element => new PlotVersionIdentification(element.Id, element.CurrentVersion.Version));

        // Сюжет проверяем отдельно: вводную удалённого сюжета можно восстановить, а сам он останется удалённым.
        PlotElementDetailsDto[] found = [.. requested
            .Select(element => element.Version is { } version
                ? exact.GetValueOrDefault(new PlotVersionIdentification(element.Id, version))
                : last.GetValueOrDefault(element.Id))
            .WhereNotNull()
            .Where(element => element.IsActive && element.PlotFolderIsActive)];

        var mentions = await LoadMentions(projectInfo, found.Select(element => element.CurrentVersion.Content));

        return [.. found.Select(element => ToElementInfo(element, projectInfo, mentions))];
    }

    public async Task<PlotInfo?> UpdatePlot(PlotFolderIdentification plotFolderId, PlotFolderChanges changes, PlotEditSource source)
    {
        // Форма сайта держит теги в строке названия: при следующем сохранении там #слово стало бы тегом.
        // Проверка здесь, а не в сервисе: сама форма после разбора строки может оставить в названии «#за́мок» с ударением.
        if (changes.Title?.ExtractTagNames().FirstOrDefault() is { } tag)
        {
            throw new JoinValidationException($"В названии сюжета не может быть тега «#{tag}»: теги передавайте в tags.");
        }

        await plotService.UpdatePlotFolder(plotFolderId, source switch
        {
            PlotEditSource.Mcp => await MarkSummary(plotFolderId, changes),
            PlotEditSource.XGameApi => changes,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
        });

        // Не исключение: правка уже записана, и «не найден» выдало бы её за отказ.
        return (await GetPlots(plotFolderId.ProjectId, [plotFolderId.PlotFolderId])).SingleOrDefault();
    }

    private async Task<PlotFolderChanges> MarkSummary(PlotFolderIdentification plotFolderId, PlotFolderChanges changes)
    {
        if (string.IsNullOrWhiteSpace(changes.Summary))
        {
            return changes;
        }

        // Те же проверки сделает и сервис, но прежний текст читаем раньше него.
        _ = (await projectMetadataRepository.GetProjectMetadata(plotFolderId.ProjectId))
            .RequestMasterAccess(currentUserAccessor, Permission.CanManagePlots)
            .EnsureProjectActive();

        // Если сюжета нет, об этом скажет сервис.
        var current = (await plotRepository.GetPlotFolderDetails([plotFolderId])).SingleOrDefault();
        return changes with { Summary = PlotSummaryMark.Apply(changes.Summary, current?.MasterSummary?.Value) };
    }

    private async Task<ProjectInfo> GetProjectForMaster(ProjectIdentification projectId)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        return projectInfo.RequestMasterAccess(currentUserAccessor);
    }

    /// <summary>
    /// Страница после сюжета <paramref name="after"/>. Он ищется до применения <paramref name="filter"/>, поэтому
    /// листать можно дальше, даже если его тем временем пометили удалённым. Если его нет в <paramref name="plots"/>
    /// совсем (удалён физически, отвязан от адресата), место неизвестно — это ошибка.
    /// </summary>
    private static (PlotFolderListItemDto[] Plots, int TotalCount, bool HasMore) TakePage(
        IReadOnlyList<PlotFolderListItemDto> plots,
        Func<PlotFolderListItemDto, bool> filter,
        PlotFolderIdentification? after)
    {
        var tail = plots.AsEnumerable();
        if (after is not null)
        {
            if (!plots.Any(plot => plot.Id == after))
            {
                throw new JoinRpgEntityNotFoundException(after.PlotFolderId, "PlotFolder");
            }
            tail = plots.SkipWhile(plot => plot.Id != after).Skip(1);
        }

        // На один больше страницы — чтобы узнать, есть ли следующая.
        var found = tail.Where(filter).Take(IPlotApiViewService.PageSize + 1).ToArray();

        return ([.. found.Take(IPlotApiViewService.PageSize)], plots.Count(filter), found.Length > IPlotApiViewService.PageSize);
    }

    /// <summary>Каждое слово должно найтись, но не обязательно в одном поле.</summary>
    private static bool MatchesWords(PlotFolderListItemDto plot, string[] words)
    {
        if (words.Length == 0)
        {
            return true;
        }

        var text = PlotTextSearch.Normalize(string.Join('\n', [plot.MasterTitle, .. plot.Tags, plot.MasterSummary?.Value ?? ""]));
        return words.All(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    private static bool MatchesStatus(PlotFolderListItemDto plot, PlotStatusFilterEnum status) => status switch
    {
        PlotStatusFilterEnum.Any => true,
        PlotStatusFilterEnum.InWork => !plot.Completed,
        PlotStatusFilterEnum.Completed => plot.Completed,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    /// <summary>
    /// У мастерского текста «опубликовано» значит лишь «готов»: игрокам он не адресован
    /// (docs/plot-visibility.md). Отдать номер — значит сообщить обратное.
    /// </summary>
    private static int? ToPublishedToPlayers(int? publishedVersion, bool isMasterOnly) => isMasterOnly ? null : publishedVersion;

    private static PlotSearchItem ToSearchItem(PlotFolderListItemDto plot)
    {
        var (summary, truncated) = ToListSummary(plot);

        return new PlotSearchItem
        {
            PlotFolderId = plot.Id.PlotFolderId,
            Title = plot.MasterTitle,
            Summary = summary,
            SummaryTruncated = truncated,
            Tags = [.. plot.Tags],
            Status = ToStatus(plot.Completed),
            ElementsCount = plot.ActiveElementsCount,
        };
    }

    private static PlotElementSearchItem ToSearchItem(PlotElementDetailsDto element, string[] words, CharacterIdentification? mentionedCharacterId)
    {
        var text = element.CurrentVersion.Content?.Value ?? "";
        var todo = element.CurrentVersion.TodoField ?? "";

        var inText = PlotTextSearch.FindFirst(text, words)
            ?? (mentionedCharacterId is null
                ? null
                : PlotTextSearch.FindDirective(text, characterDirectives, mentionedCharacterId.CharacterId));
        var inTodo = inText is null ? PlotTextSearch.FindFirst(todo, words) : null;

        return new PlotElementSearchItem
        {
            PlotElementId = element.Id.PlotElementId,
            PlotFolderId = element.Id.PlotFolderId.PlotFolderId,
            PlotTitle = element.PlotFolderMasterTitle,
            TargetCharacters = [.. element.Target.CharacterTargets.Select(target => ToReference(target.CharacterId, target.Name))],
            TargetGroups = [.. element.Target.GroupTargets.Select(target => ToHeader(target.CharacterGroupId, target.Name))],
            IsMasterOnly = element.IsMasterOnly,
            LastVersion = element.LastVersionNumber,
            PublishedVersion = ToPublishedToPlayers(element.PublishedVersion, element.IsMasterOnly),
            FragmentPlace = inTodo is null ? PlotFragmentPlaceEnum.Text : PlotFragmentPlaceEnum.Todo,
            // База сравнивает строки по своим правилам и может найти то, чего не видит .NET: тогда — начало текста.
            Fragment = inTodo is { } match
                ? PlotTextSearch.GetFragment(todo, match)
                : PlotTextSearch.GetFragment(text, inText ?? (0, 0)),
            TextLength = text.Length,
        };
    }

    private static PlotForTarget ToPlotForTarget(
        PlotFolderListItemDto plot,
        IEnumerable<PlotTextDto> elements,
        Func<PlotTextDto, bool> isDirect)
    {
        var (summary, truncated) = ToListSummary(plot);

        return new PlotForTarget
        {
            PlotFolderId = plot.Id.PlotFolderId,
            Title = plot.MasterTitle,
            Summary = summary,
            SummaryTruncated = truncated,
            Tags = [.. plot.Tags],
            Status = ToStatus(plot.Completed),
            ElementsCount = plot.ActiveElementsCount,
            TargetedElements = [.. elements.Select(element => new PlotElementForTarget
            {
                PlotElementId = element.Id.PlotElementId.PlotElementId,
                Relation = isDirect(element) ? PlotTargetRelationEnum.Direct : PlotTargetRelationEnum.ViaGroup,
                LastVersion = element.Id.Version,
                PublishedVersion = element.PublishedVersion,
            })],
        };
    }

    private static (string? Summary, bool Truncated) ToListSummary(PlotFolderListItemDto plot)
    {
        var summary = NullIfEmpty(plot.MasterSummary?.Value);
        return summary?.Length > IPlotApiViewService.ListSummaryLength ? (TruncateByWord(summary), true) : (summary, false);
    }

    /// <summary>
    /// Режет по пробелу: обрезанный посередине %персонаж123 стал бы ссылкой на другого персонажа.
    /// </summary>
    private static string TruncateByWord(string summary)
    {
        // Символ сразу за границей тоже годится: тогда последнее слово уместилось целиком.
        var end = IPlotApiViewService.ListSummaryLength;
        while (end > 0 && !char.IsWhiteSpace(summary[end]))
        {
            end--;
        }

        return summary[..(end > 0 ? end : IPlotApiViewService.ListSummaryLength)].TrimEnd();
    }

    private static PlotStatusEnum ToStatus(bool completed) => completed ? PlotStatusEnum.Completed : PlotStatusEnum.InWork;

    private static PlotInfo ToPlotInfo(PlotFolderDetailsDto plot, ProjectInfo projectInfo, MentionNames mentions) => new()
    {
        PlotFolderId = plot.Id.PlotFolderId,
        Title = plot.MasterTitle,
        Summary = NullIfEmpty(plot.MasterSummary?.Value),
        Todo = NullIfEmpty(plot.TodoField),
        Tags = [.. plot.Tags],
        Status = ToStatus(plot.Completed),
        Mentions = mentions.For(plot.MasterSummary),
        Elements = [.. plot.Elements.Where(element => element.IsActive).Select(element => ToElementInfo(element, projectInfo, mentions))],
    };

    private static PlotElementInfo ToElementInfo(PlotElementDetailsDto element, ProjectInfo projectInfo, MentionNames mentions)
    {
        var version = element.CurrentVersion;

        return new PlotElementInfo
        {
            PlotElementId = element.Id.PlotElementId,
            PlotFolderId = element.Id.PlotFolderId.PlotFolderId,
            PlotTitle = element.PlotFolderMasterTitle,
            ElementType = ToElementType(element.ElementType),
            TargetCharacters = [.. element.Target.CharacterTargets.Select(target => ToReference(target.CharacterId, target.Name))],
            // Не ApiInfoBuilder.ToGroupHeaders: он прячет спецгруппы, а вводную адресуют и им.
            TargetGroups = [.. element.Target.GroupTargets.Select(target => ToHeader(target.CharacterGroupId, target.Name))],
            IsMasterOnly = element.IsMasterOnly,
            IsCompleted = element.IsCompleted,
            LastVersion = element.LastVersionNumber,
            PublishedVersion = ToPublishedToPlayers(element.PublishedVersion, element.IsMasterOnly),
            Version = version.Version,
            Text = NullIfEmpty(version.Content?.Value),
            Todo = NullIfEmpty(version.TodoField),
            ModifiedAt = version.ModifiedAt,
            ModifiedBy = version.Author is { } author
                ? new PlotVersionAuthor { UserId = author.UserId.Value, DisplayName = author.DisplayName.DisplayName }
                : null,
            Mentions = mentions.For(version.Content),
            RoleGridId = element.RolesListId?.ProjectRolesListId,
            RoleGridName = element.RolesListId is { } rolesListId ? projectInfo.GetRolesListByIdOrDefault(rolesListId)?.Name : null,
        };
    }

    private static PlotElementTypeEnum ToElementType(PlotElementType elementType) => elementType switch
    {
        PlotElementType.RegularPlot => PlotElementTypeEnum.RegularPlot,
        PlotElementType.Handout => PlotElementTypeEnum.Handout,
        PlotElementType.RoleGrid => PlotElementTypeEnum.RoleGrid,
        _ => throw new ArgumentOutOfRangeException(nameof(elementType), elementType, null),
    };

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static CharacterReference ToReference(CharacterIdentification id, string name)
        => new() { CharacterId = id.CharacterId, CharacterName = name };

    private static GroupHeader ToHeader(CharacterGroupIdentification id, string name)
        => new() { CharacterGroupId = id.CharacterGroupId, CharacterGroupName = name };

    /// <summary>Имена всех, кто упомянут в <paramref name="texts"/>, одним запросом.</summary>
    private async Task<MentionNames> LoadMentions(ProjectInfo projectInfo, IEnumerable<MarkdownString?> texts)
    {
        CharacterIdentification[] characterIds = [.. texts
            .SelectMany(text => text.ExtractEntityLinks())
            .Where(link => characterDirectives.Contains(link.Match))
            .Select(link => new CharacterIdentification(projectInfo.ProjectId, link.Index))
            .Distinct()];

        var characters = characterIds.Length == 0
            ? []
            : await characterInfoRepository.GetCharactersForLinks(projectInfo.ProjectId, characterIds, []);

        return new MentionNames(projectInfo, characters.ToDictionary(character => character.Id, character => character.CharacterName));
    }

    private sealed class MentionNames(ProjectInfo projectInfo, Dictionary<CharacterIdentification, string> characterNames)
    {
        /// <summary>Упомянутые в тексте. Директивы с несуществующими номерами пропускаются.</summary>
        public PlotMentions? For(MarkdownString? text)
        {
            var links = text.ExtractEntityLinks();

            CharacterReference[] characters = [.. links
                .Where(link => characterDirectives.Contains(link.Match))
                .Select(link => new CharacterIdentification(projectInfo.ProjectId, link.Index))
                .Distinct()
                .Where(characterNames.ContainsKey)
                .Select(id => ToReference(id, characterNames[id]))];

            GroupHeader[] groups = [.. links
                .Where(link => groupDirectives.Contains(link.Match))
                .Select(link => new CharacterGroupIdentification(projectInfo.ProjectId, link.Index))
                .Distinct()
                .Where(projectInfo.GroupTree.Contains)
                .Select(id => ToHeader(id, projectInfo.GroupTree.GetGroupById(id).Name))];

            return characters.Length + groups.Length == 0 ? null : new PlotMentions { Characters = characters, Groups = groups };
        }
    }
}
