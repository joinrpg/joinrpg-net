using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.Web.Plots.Elements;

/// <summary>Вводная в списке сюжета: заголовок и текст версии, которую показываем.</summary>
/// <param name="Content">Готовый HTML текста вводной.</param>
/// <param name="Visible">Можно ли показать вводную пользователю; решает сервер (<see cref="PlotAccessArguments.CanViewElement"/>).</param>
/// <param name="RolesListId">Сетка ролей вводной-сетки (ADR029); null у остальных типов.</param>
/// <param name="RolesListName">Имя сетки; null, если сетка удалена.</param>
public record PlotElementPanelViewModel(
    PlotElementIdentification ElementId,
    PlotStatus Status,
    PlotElementTypeView ElementType,
    bool IsMasterOnly,
    string ShortContent,
    string Content,
    string? Todo,
    TargetsInfo Target,
    DateTimeOffset ModifiedAt,
    UserLinkViewModel? Author,
    DateTimeOffset? PrevModifiedAt,
    DateTimeOffset? NextModifiedAt,
    PlotVersionIdentification CurrentVersion,
    PlotVersionIdentification? PublishedVersion,
    bool HasMasterAccess,
    bool HasEditAccess,
    bool Visible,
    ProjectRolesListIdentification? RolesListId = null,
    string? RolesListName = null) : IMoveableListItem
{
    public bool ThisPublished => PublishedVersion?.Version == CurrentVersion.Version;

    public PlotVersionIdentification Version(int version) => CurrentVersion with { Version = version };

    /// <summary>Перестановка вводных внутри своего сюжета без перезагрузки (#238): родитель — сюжет.</summary>
    string IMoveableListItem.Id => ElementId.ToString();

    string IMoveableListItem.ParentId => ElementId.PlotFolderId.ToString();

    string IMoveableListItem.DisplayText => ShortContent;

    string IMoveableListItem.Subtext => Todo ?? "";
}
