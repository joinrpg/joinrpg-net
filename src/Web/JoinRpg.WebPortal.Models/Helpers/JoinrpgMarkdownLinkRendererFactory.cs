using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.Markdown;

namespace JoinRpg.Web.Models.Helpers;

/// <summary>
/// Единственное место, которое знает, какие данные нужны <see cref="JoinrpgMarkdownLinkRenderer"/>,
/// и как их загрузить.
/// </summary>
/// <remarks>
/// Рендерер синхронный, поэтому данные грузятся заранее: <see cref="Load(JoinRpg.DomainTypes.ProjectIdentification, IEnumerable{PlotTextDto})"/> сначала собирает
/// директивы из текстов страницы и грузит только тех персонажей, на которых они ссылаются.
/// Раньше ради этого грузился EF-граф всего проекта с заявками и игроками — на больших проектах
/// это был один из самых тяжёлых запросов (#6351).
/// </remarks>
public class JoinrpgMarkdownLinkRendererFactory(
    ICharacterInfoRepository characterInfoRepository,
    IProjectMetadataRepository projectMetadataRepository)
{
    /// <summary>
    /// Рендерер, который не разворачивает ничего. Для страниц, где рендерить нечего — чтобы не
    /// тащить вниз nullable-рендерер.
    /// </summary>
    public static ILinkRenderer NoDirectives => DoNothingLinkRenderer.Instance;

    /// <summary>Рендерер для текстов вводных персонажа или заявки.</summary>
    public Task<ILinkRenderer> Load(ProjectIdentification projectId, IEnumerable<PlotTextDto> plots)
        => Load(projectId, plots.Select(plot => (MarkdownString?)plot.Content));

    /// <summary>Рендерер для папок сюжетов: их кратких содержаний и текстов вводных.</summary>
    public Task<ILinkRenderer> Load(ProjectIdentification projectId, IEnumerable<PlotFolderDetailsDto> folders)
        => Load(projectId, folders.SelectMany(folder => folder.Elements
            .Select(element => element.CurrentVersion.Content)
            .Prepend(folder.MasterSummary)));

    /// <summary>Рендерер для кратких содержаний в списке сюжетов.</summary>
    public Task<ILinkRenderer> Load(ProjectIdentification projectId, IEnumerable<PlotFolderListItemDto> folders)
        => Load(projectId, folders.Select(folder => folder.MasterSummary));

    /// <summary>Рендерер для текста одной вводной.</summary>
    public Task<ILinkRenderer> Load(PlotElementDetailsDto element)
        => Load(element.Id.ProjectId, [element.CurrentVersion.Content]);

    /// <summary>
    /// Собирает рендерер для <paramref name="texts"/>. Рендерить им можно только эти тексты:
    /// персонажи, на которых ссылаются другие, не загружены.
    /// </summary>
    public async Task<ILinkRenderer> Load(ProjectIdentification projectId, IEnumerable<MarkdownString?> texts)
    {
        var links = texts.SelectMany(text => text.ExtractEntityLinks()).ToList();
        if (links.Count == 0)
        {
            return NoDirectives;
        }

        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);

        CharacterIdentification[] characterIds = [.. links
            .Where(link => link.Match is "%персонаж" or "%контакты")
            .Select(link => new CharacterIdentification(projectId, link.Index))
            .Distinct()];

        // Номер группы в тексте может быть любым: несуществующие отбрасываем, иначе дерево бросит.
        var groupIds = projectInfo.GroupTree.GetChildGroupIdsIncludingThis(links
            .Where(link => link.Match == "%список")
            .Select(link => new CharacterGroupIdentification(projectId, link.Index))
            .Where(projectInfo.GroupTree.Contains));

        IReadOnlyCollection<CharacterLinkEntry> characters = characterIds.Length == 0 && groupIds.Count == 0
            ? []
            : await characterInfoRepository.GetCharactersForLinks(projectId, characterIds, groupIds);

        return new JoinrpgMarkdownLinkRenderer(projectInfo, characters);
    }
}
