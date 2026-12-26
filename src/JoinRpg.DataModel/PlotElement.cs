using JoinRpg.DomainTypes.Plots;
using JoinRpg.Helpers;

namespace JoinRpg.DataModel;

public class PlotElement : IProjectEntity, IDeletableSubEntity
{
    public int PlotElementId { get; set; }

    public int ProjectId { get; set; }

    public virtual Project Project { get; set; }

    int IOrderableEntity.Id => PlotElementId;

    public int PlotFolderId { get; set; }

    public PlotFolder PlotFolder { get; set; }

    public virtual ICollection<CharacterGroup> TargetGroups { get; set; }

    public virtual ICollection<Character> TargetCharacters { get; set; }

    //TODO: Add here "mentioned characters" concept


    public virtual ICollection<PlotElementTexts> Texts { get; set; } = new HashSet<PlotElementTexts>();

    public DateTime CreatedDateTime { get; set; }

    public DateTime ModifiedDateTime { get; set; }

    public bool IsCompleted { get; set; }

    public bool CanBePermanentlyDeleted => false;
    public bool IsActive { get; set; }

    public PlotElementType ElementType { get; set; }

    /// <summary>
    /// Ссылка на сохранённую сетку ролей (ProjectRolesList). Заполнен только при
    /// <see cref="ElementType"/> == RoleGrid. Без FK — жёсткое удаление сетки не блокируется,
    /// валидация принадлежности проекту — в сервисе (ADR029).
    /// </summary>
    public int? ProjectRolesListId { get; set; }

    /// <summary>
    /// Мастерский текст: игрокам не показывается никогда, посторонним — только когда опубликован сюжет всей игры
    /// (<see cref="ProjectDetails.PublishPlot"/>).
    /// </summary>
    public bool IsMasterOnly { get; set; }

    /// <summary>
    /// Версия, опубликованная адресатам вводной (игрокам персонажей и групп); <c>null</c> — не опубликована.
    /// Мастерских материалов сюжета не открывает: для этого есть <see cref="ProjectDetails.PublishPlot"/>,
    /// см. docs/plot-visibility.md.
    /// </summary>
    public int? Published { get; set; }
}

//Sometimes we need to load bunch of plots w/o texts...
public class PlotElementTexts : IOrderableEntity
{
    public int PlotElementId { get; set; }


    public MarkdownDbValue Content { get; set; } = new MarkdownDbValue();

    public string TodoField { get; set; }

    public int Version { get; set; }
    public DateTime ModifiedDateTime { get; set; }
    public virtual User AuthorUser { get; set; }
    public int? AuthorUserId { get; set; }
    public PlotElement PlotElement { get; set; }

    int IOrderableEntity.Id => PlotElementId;
}
