using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DomainTypes;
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
    /// <summary>Вводные с версиями текста — по одной записи на версию.</summary>
    public List<PlotElementDetailsDto> Elements { get; } = [];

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

    /// <summary>По id, как в базе: <see cref="TargetsInfo.HasIntersections"/> сравнивает и имена.</summary>
    private static bool IsTargeted(TargetsInfo element, TargetsInfo requested)
        => element.CharacterTargets.Select(target => target.CharacterId)
                .Intersect(requested.CharacterTargets.Select(target => target.CharacterId)).Any()
            || element.GroupTargets.Select(target => target.CharacterGroupId)
                .Intersect(requested.GroupTargets.Select(target => target.CharacterGroupId)).Any();

    public void Dispose() { }

    public Task<IReadOnlyList<PlotFolderListItemDto>> GetPlots(ProjectIdentification projectId) => throw new NotSupportedException();
    public Task<IReadOnlyList<PlotFolderHeaderDto>> GetPlotFolderHeaders(ProjectIdentification projectId) => throw new NotSupportedException();
    public Task<PlotFolderDetailsDto?> GetPlotFolderDetails(PlotFolderIdentification plotFolderId) => throw new NotSupportedException();
    public Task<IReadOnlyList<PlotFolderDetailsDto>> GetPlotFolderDetails(IReadOnlyCollection<PlotFolderIdentification> plotFolderIds) => throw new NotSupportedException();
    public Task<IReadOnlyCollection<PlotElement>> GetDirectPlotsForCharacter(CharacterIdentification characterId) => throw new NotSupportedException();
    public Task<IReadOnlyList<PlotFolderDetailsDto>> GetActivePlotFolders(ProjectIdentification projectId) => throw new NotSupportedException();
    public Task<IReadOnlyList<PlotFolderListItemDto>> GetPlotsForTargets(ProjectIdentification projectId, TargetsInfo targets) => throw new NotSupportedException();
    public Task<IReadOnlyList<PlotFolderListItemDto>> GetPlotsByTag(ProjectIdentification projectId, string tagName) => throw new NotSupportedException();
}
