using JoinRpg.Common.WebComponents;
using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.Domain;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Interfaces;
using JoinRpg.Markdown;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Plots;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;

namespace JoinRpg.Web.Models.Plot;

public class EditPlotFolderViewModel : PlotFolderViewModelBase
{
    public PlotFolderIdentification PlotFolderId { get; }

    public IReadOnlyList<PlotElementListItemViewModel> Elements { get; }

    public bool HasEditAccess { get; }

    public bool HasMasterAccess { get; }

    public IReadOnlyList<string> TagNames { get; }

    /// <summary>
    /// Форма правки сюжета; <c>null</c>, если у пользователя нет права править сюжеты или проект в архиве.
    /// Уходит в разметку страницы параметром острова, поэтому без права её нельзя даже заполнять.
    /// </summary>
    public PlotFolderFormViewModel? Form { get; }

    /// <summary>
    /// Краткое содержание для тех, у кого нет <see cref="Form"/>; <c>null</c>, если есть форма, поле не
    /// заполнено или пользователю его видеть нельзя.
    /// </summary>
    public PlotFolderSummaryViewModel? Summary { get; }

    public EditPlotFolderViewModel(PlotFolderDetailsDto folder, ILinkRenderer linkRenderer, ICurrentUserAccessor currentUser, IUriService uriService, ProjectInfo projectInfo)
    {
        ArgumentNullException.ThrowIfNull(folder);

        PlotFolderId = folder.Id;
        ProjectId = folder.Id.ProjectId.Value;
        PlotFolderMasterTitle = folder.MasterTitle;
        Status = folder.GetStatus();
        TagNames = folder.Tags;
        Elements = PlotElementListItemViewModel.FromFolder(folder, currentUser, projectInfo, linkRenderer);

        HasMasterAccess = projectInfo.HasMasterAccess(currentUser);
        HasEditAccess = HasMasterAccess && projectInfo.IsActive;

        // Страницу опубликованных сюжетов видят и игроки, TODO — только для мастеров.
        TodoField = HasMasterAccess ? folder.TodoField : "";

        if (projectInfo.HasMasterAccess(currentUser, Permission.CanManagePlots) && projectInfo.IsActive)
        {
            Form = new PlotFolderFormViewModel
            {
                ProjectId = folder.Id.ProjectId,
                PlotFolderId = folder.Id,
                PlotFolderTitleAndTags = string.Join(" ", [folder.MasterTitle, .. folder.Tags.Select(tag => "#" + tag)]),
                Summary = folder.MasterSummary?.Value ?? "",
                TodoField = folder.TodoField,
                IsActive = folder.IsActive,
            };
        }
        else
        {
            Summary = PlotFolderSummaryBuilder.Build(folder, AccessArgumentsFactory.CreatePlot(projectInfo, currentUser), linkRenderer);
        }
    }
}


public class PlotElementListItemViewModel : IProjectIdAware
{
    public static IReadOnlyList<PlotElementListItemViewModel> FromFolder(PlotFolderDetailsDto folder, ICurrentUserAccessor currentUserAccessor, ProjectInfo projectInfo, ILinkRenderer linkRenderer)
    {
        var accessArguments = AccessArgumentsFactory.CreatePlot(projectInfo, currentUserAccessor);

        // Модель уходит в параметры WebAssembly-острова, то есть в исходник страницы, поэтому скрывать
        // вводные при отрисовке мало.
        return [.. folder.Elements
            .Where(e => CanView(e, accessArguments))
            .Select(e => new PlotElementListItemViewModel(
                e, accessArguments, linkRenderer, projectInfo: projectInfo))];
    }

    private static bool CanView(PlotElementDetailsDto element, PlotAccessArguments accessArguments)
        => accessArguments.CanViewElement(element.IsActive, element.IsMasterOnly, element.IsLastVersionPublished);

    public PlotElementListItemViewModel(
        PlotElementDetailsDto element,
        PlotAccessArguments accessArguments,
        ILinkRenderer renderer,
        bool printMode = false,
        ProjectInfo? projectInfo = null)
    {
        var currentVersionText = element.CurrentVersion;

        CurrentVersion = currentVersionText.Version;
        CurrentVersion2 = new PlotVersionIdentification(element.Id, CurrentVersion);

        PlotElementId = element.Id.PlotElementId;
        PlotElementIdentification = element.Id;
        // Цели вводной «только для мастеров» панель не рисует — не-мастеру их и не отдаём.
        Target = element.IsMasterOnly && !accessArguments.HasMasterAccess ? new TargetsInfo([], []) : element.Target;
        Content = currentVersionText.Content.ToHtmlString(renderer);
        TodoField = accessArguments.HasMasterAccess ? currentVersionText.TodoField : "";
        ProjectId = element.Id.ProjectId.Value;
        PlotFolderId = element.Id.PlotFolderId.PlotFolderId;
        Status = element.GetStatus();
        ElementType = (PlotElementTypeView)element.ElementType;
        IsMasterOnly = element.IsMasterOnly;
        RolesListId = element.RolesListId;
        // Сетка могла быть удалена — ссылка мягкая (ADR029), тогда имя не резолвится.
        RolesListName = RolesListId is not null && projectInfo is not null
            ? projectInfo.GetRolesListByIdOrDefault(RolesListId)?.Name
            : null;
        ShortContent = currentVersionText.Content.TakeWords(10).WithDefaultStringValue("***").ToPlainTextWithoutHtmlEscape(renderer);

        HasMasterAccess = accessArguments.HasMasterAccess;
        HasEditAccess = accessArguments.HasEditAccess;
        Visible = CanView(element, accessArguments);

        ModifiedDateTime = currentVersionText.ModifiedAt;
        Author = currentVersionText.Author is null || !accessArguments.HasMasterAccess ? null : new UserLinkViewModel(currentVersionText.Author);
        PrevModifiedDateTime = element.PrevVersionModifiedAt;
        NextModifiedDateTime = element.NextVersionModifiedAt;

        PlotFolderMasterTitle = element.PlotFolderMasterTitle;

        PublishedVersion = element.PublishedVersion;
        PubishedVersion2 = element.PublishedVersion is null
            ? null
            : new PlotVersionIdentification(element.Id, element.PublishedVersion.Value);
        PrintMode = printMode;
    }

    [ReadOnly(true)]
    public int ProjectId { get; }
    [ReadOnly(true)]
    public int PlotFolderId { get; }
    [ReadOnly(true)]
    public int PlotElementId { get; }

    [ReadOnly(true)]
    public PlotElementIdentification PlotElementIdentification { get; }

    [Display(Name = "Текст вводной"), UIHint("MarkdownString")]
    public JoinHtmlString Content { get; }

    public string ShortContent { get; }

    public DateTime ModifiedDateTime { get; }

    public UserLinkViewModel? Author { get; }

    public DateTime? PrevModifiedDateTime { get; }

    public DateTime? NextModifiedDateTime { get; }

    [Display(Name = "TODO (что доделать для мастеров)"), DataType(DataType.MultilineText)]
    public string TodoField { get; }

    [ReadOnly(true), Display(Name = "Статус")]
    public PlotStatus Status { get; }

    [ReadOnly(true)]
    public TargetsInfo Target { get; }

    public PlotElementTypeView ElementType { get; }
    public bool IsMasterOnly { get; }

    /// <summary>Сетка ролей вводной-сетки (ADR029); null у остальных типов.</summary>
    public ProjectRolesListIdentification? RolesListId { get; }

    /// <summary>Имя сетки; null, если сетка удалена или проект не передан.</summary>
    public string? RolesListName { get; }

    public bool HasMasterAccess { get; }
    public bool HasEditAccess { get; }

    /// <summary>Пользователю можно показать эту вводную.</summary>
    public bool Visible { get; }

    public int CurrentVersion { get; }

    public PlotVersionIdentification CurrentVersion2 { get; }

    public int? PublishedVersion { get; }

    public PlotVersionIdentification? PubishedVersion2 { get; }
    public string PlotFolderMasterTitle { get; }

    public bool PrintMode { get; }

    public PlotElementPanelViewModel ToPanel() => new(
        PlotElementIdentification,
        Status,
        ElementType,
        IsMasterOnly,
        ShortContent,
        Content.ToHtmlString(),
        TodoField,
        Target,
        AsUtc(ModifiedDateTime),
        Author,
        PrevModifiedDateTime is { } prev ? AsUtc(prev) : null,
        NextModifiedDateTime is { } next ? AsUtc(next) : null,
        CurrentVersion2,
        PubishedVersion2,
        HasMasterAccess,
        HasEditAccess,
        Visible,
        RolesListId,
        RolesListName);

    // Даты версий хранятся в UTC; шаблон EventTime сравнивал их с DateTime.UtcNow.
    private static DateTimeOffset AsUtc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
