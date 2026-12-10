using JoinRpg.Web.ProjectCommon.KogdaIgra;
using JoinRpg.Web.ProjectCommon.Projects;

namespace JoinRpg.Web.AdminTools;

public record ProjectAdminListItemViewModel(
    ProjectIdentification ProjectId,
    string ProjectName,
    DateOnly LastUpdatedAt,
    IReadOnlyCollection<KogdaIgraCardViewModel>? KiLinks,
    IReadOnlyCollection<KogdaIgraShortViewModel> DeletedKiLinks
    ) : IProjectLinkViewModel
{
    /// <summary>
    /// Проект привязан к игре, удалённой на КогдаИгре: привязку надо заменить.
    /// Удалённые игры в <see cref="KogdaIgraIds"/> не входят — сохранение привязки их снимает.
    /// </summary>
    public bool HasDeletedKiLinks => DeletedKiLinks.Count > 0;

    public IEnumerable<KogdaIgraIdentification> KogdaIgraIds => KiLinks?.Select(x => x.KogdaIgraId) ?? [];
    public bool DisableKogdaIgraMapping => KiLinks is not null && KiLinks.Count == 0;
}
