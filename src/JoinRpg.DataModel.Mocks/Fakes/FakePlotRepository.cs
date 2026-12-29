using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Plots;

namespace JoinRpg.DataModel.Mocks.Fakes;

/// <summary>
/// Репозиторий сюжетов поверх списков, которые наполняет тест, — общий для всех тестовых проектов.
/// </summary>
/// <remarks>
/// Отбирает как настоящий репозиторий, а порядок не меняет: в каком тест добавил, в таком и отдаёт.
/// Отличия: мастерские тексты в <see cref="Texts"/> не отсеиваются (настоящий их по адресатам не ищет),
/// а для несуществующей версии вводной вместо исключения возвращается <c>null</c>. Методы, которые пока никому не понадобились, бросают
/// <see cref="NotSupportedException"/>.
/// </remarks>
public sealed class FakePlotRepository : IPlotRepository
{
    /// <summary>Сюжеты для списков, в порядке мастеров.</summary>
    public List<PlotFolderListItemDto> Folders { get; } = [];

    /// <summary>Сюжеты со вводными.</summary>
    public List<PlotFolderDetailsDto> FolderDetails { get; } = [];

    /// <summary>Вводные с версиями текста — по одной записи на версию.</summary>
    public List<PlotElementDetailsDto> Elements { get; } = [];

    /// <summary>
    /// <see cref="FindActiveElements"/> находит всё, что бы ни искали: сравнение строк в базе и в .NET
    /// расходится, и сервис должен пережить находку, которой сам не видит.
    /// </summary>
    public bool FindEverything { get; set; }

    /// <summary>Тексты вводных для выборок по адресатам.</summary>
    public List<PlotTextDto> Texts { get; } = [];

    /// <summary>
    /// С какой спецификацией был последний запрос — по ней тесты проверяют, что сервис просит
    /// нужные типы вводных и нужную версию.
    /// </summary>
    public PlotSpecification? RequestedSpecification { get; private set; }

    public Task<PlotElementDetailsDto?> GetPlotElementDetails(PlotElementIdentification elementId, int? version = null)
        => Task.FromResult(Elements.SingleOrDefault(element =>
            element.Id == elementId && element.CurrentVersion.Version == (version ?? element.LastVersionNumber)));

    public Task<IReadOnlyList<PlotElementDetailsDto>> GetPlotElementDetails(IReadOnlyCollection<PlotElementIdentification> elementIds)
        => Task.FromResult<IReadOnlyList<PlotElementDetailsDto>>([.. elementIds.EnsureSameProject().Distinct().SelectMany(id => Elements
            .Where(element => element.Id == id && element.CurrentVersion.Version == element.LastVersionNumber))]);

    public Task<IReadOnlyList<PlotElementDetailsDto>> GetPlotElementDetails(IReadOnlyCollection<PlotVersionIdentification> versionIds)
        => Task.FromResult<IReadOnlyList<PlotElementDetailsDto>>([.. versionIds.EnsureSameProject().Distinct().SelectMany(id => Elements
            .Where(element => element.Id == id.PlotElementId && element.CurrentVersion.Version == id.Version))]);

    public Task<IReadOnlyList<PlotFolderDetailsDto>> GetPlotFolderDetails(IReadOnlyCollection<PlotFolderIdentification> plotFolderIds)
        => Task.FromResult<IReadOnlyList<PlotFolderDetailsDto>>(
            [.. plotFolderIds.EnsureSameProject().Distinct().SelectMany(id => FolderDetails.Where(folder => folder.Id == id))]);

    public Task<IReadOnlyList<PlotFolderListItemDto>> GetPlots(ProjectIdentification projectId)
        => Task.FromResult<IReadOnlyList<PlotFolderListItemDto>>([.. Folders.Where(folder => folder.Id.ProjectId == projectId)]);

    /// <remarks>Как и настоящий, отдаёт и удалённые сюжеты.</remarks>
    public Task<IReadOnlyList<PlotFolderListItemDto>> GetPlotsForTargets(ProjectIdentification projectId, TargetsInfo targets)
        => Task.FromResult<IReadOnlyList<PlotFolderListItemDto>>([.. Folders.Where(folder =>
            folder.Id.ProjectId == projectId
            && Texts.Any(text => text.Id.PlotElementId.PlotFolderId == folder.Id && IsTargeted(text.Target, targets)))]);

    public Task<IReadOnlyCollection<PlotTextDto>> GetPlotsBySpecification(PlotSpecification plotSpecification)
    {
        RequestedSpecification = plotSpecification;
        return Task.FromResult<IReadOnlyCollection<PlotTextDto>>([.. Texts.Where(text =>
            text.IsActive
            && plotSpecification.ElementTypes.Contains(text.ElementType)
            && plotSpecification.VersionFilter switch
            {
                PlotVersionFilter.PublishedVersion => text.Published,
                PlotVersionFilter.LatestVersion => text.Latest,
                _ => throw new NotSupportedException(),
            }
            && IsTargeted(text.Target, plotSpecification.Targets))]);
    }

    public Task<IReadOnlyList<PlotElementIdentification>> FindActiveElements(ProjectIdentification projectId, IReadOnlyCollection<string> words, IReadOnlyCollection<string> anyOfInText)
        => Task.FromResult<IReadOnlyList<PlotElementIdentification>>([.. Elements
            .Where(element => element.Id.ProjectId == projectId && element.IsActive && element.PlotFolderIsActive)
            .Where(element => element.CurrentVersion.Version == element.LastVersionNumber)
            .Where(element => FindEverything
                || (words.All(word => Contains(element.CurrentVersion.Content?.Value, word) || Contains(element.CurrentVersion.TodoField, word))
                    && (anyOfInText.Count == 0 || anyOfInText.Any(text => Contains(element.CurrentVersion.Content?.Value, text)))))
            .Select(element => element.Id)]);

    private static bool Contains(string? text, string word)
        => text?.Replace('ё', 'е').Contains(word, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>По id, как в базе: <see cref="TargetsInfo.HasIntersections"/> сравнивает и имена.</summary>
    private static bool IsTargeted(TargetsInfo element, TargetsInfo requested)
        => element.CharacterTargets.Select(target => target.CharacterId)
                .Intersect(requested.CharacterTargets.Select(target => target.CharacterId)).Any()
            || element.GroupTargets.Select(target => target.CharacterGroupId)
                .Intersect(requested.GroupTargets.Select(target => target.CharacterGroupId)).Any();

    public void Dispose() { }

    public Task<IReadOnlyList<PlotFolderHeaderDto>> GetPlotFolderHeaders(ProjectIdentification projectId) => throw new NotSupportedException();
    public Task<PlotFolderDetailsDto?> GetPlotFolderDetails(PlotFolderIdentification plotFolderId)
        => Task.FromResult(FolderDetails.SingleOrDefault(folder => folder.Id == plotFolderId));
    public Task<IReadOnlyCollection<PlotElement>> GetDirectPlotsForCharacter(CharacterIdentification characterId) => throw new NotSupportedException();
    public Task<IReadOnlyList<PlotFolderDetailsDto>> GetActivePlotFolders(ProjectIdentification projectId) => throw new NotSupportedException();
    public Task<IReadOnlyList<PlotFolderListItemDto>> GetPlotsByTag(ProjectIdentification projectId, string tagName) => throw new NotSupportedException();
}
