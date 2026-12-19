using JoinRpg.DataModel.Finances;
using JoinRpg.DataModel.Projects;
using JoinRpg.Helpers;

namespace JoinRpg.DataModel;

public class Project : IProjectEntity
{
    public int ProjectId { get; set; }

    int IOrderableEntity.Id => ProjectId;

    public string ProjectName { get; set; }

    public DateTime CreatedDate { get; set; }

    public bool Active { get; set; }

    public bool IsAcceptingClaims { get; set; }

    /// <summary>
    /// Дата, когда заявки в проект были открыты в первый раз. NULL — заявки ещё ни разу не открывались.
    /// Заполняется один раз при первом включении приёма заявок; повторные открытия/закрытия не меняют.
    /// </summary>
    public DateTime? ClaimsOpenedDate { get; set; }

    /// <summary>
    /// Проект заблокирован на время восстановления данных (ADR023). Ставится только у активного проекта,
    /// <see cref="Active"/> и <see cref="IsAcceptingClaims"/> при этом не меняются.
    /// </summary>
    public bool IsBlocked { get; set; }

    public virtual ICollection<ProjectAcl> ProjectAcls { get; set; }

    public virtual ICollection<ForumThread> ForumThreads { get; set; }

    public virtual ICollection<ProjectField> ProjectFields { get; set; }

    public virtual ICollection<CharacterGroup> CharacterGroups { get; set; }

    public virtual ICollection<Character> Characters { get; set; }

    public virtual ICollection<Claim> Claims { get; set; }

    public virtual ICollection<FinanceOperation> FinanceOperations { get; set; }

    public virtual ProjectDetails Details { get; set; }

    public virtual ICollection<PlotFolder> PlotFolders { get; set; }

    Project IProjectEntity.Project => this;

    public virtual ICollection<ProjectFeeSetting> ProjectFeeSettings { get; set; }
    public virtual ICollection<PaymentType> PaymentTypes { get; set; }

    [Obsolete("Будет заменено на версию метаданных")]
    public DateTime CharacterTreeModifiedAt { get; set; } = DateTime.Now; // Чтобы не падало создание проекта.

    #region helper properties

    public IEnumerable<PaymentType> ActivePaymentTypes => PaymentTypes.Where(pt => pt.IsActive);

    public CharacterGroup RootGroup => CharacterGroups.Single(g => g.IsRoot);

    #endregion

    public virtual ICollection<GameReport2DTemplate> GameReport2DTemplates { get; set; }

    public virtual ICollection<MoneyTransfer> MoneyTransfers { get; set; }

    public virtual HashSet<KogdaIgraGame> KogdaIgraGames { get; set; } = null!;

    public virtual ICollection<ProjectRolesList> ProjectRolesLists { get; set; }

    /// <summary>Шаблоны бейджей. В <c>ProjectInfo</c> не загружаются — нужны редко, грузятся отдельно</summary>
    public virtual ICollection<ProjectBadgeTemplate> ProjectBadgeTemplates { get; set; }

    /// <summary>Статьи бюджета проекта (ADR030, ADR033). В <c>ProjectInfo</c> не загружаются — нужны редко, грузятся отдельно</summary>
    public virtual ICollection<BudgetItem> BudgetItems { get; set; }

    /// <summary>Категории статей бюджета (ADR030, ADR033). В <c>ProjectInfo</c> не загружаются — нужны редко, грузятся отдельно</summary>
    public virtual ICollection<BudgetCategory> BudgetCategories { get; set; }

    /// <summary>
    /// Типы проживания проекта (палатка, домик, номер…). Только навигация поверх уже существующего
    /// FK <c>ProjectAccommodationTypes.ProjectId</c> — новых колонок нет (ADR015).
    /// </summary>
    public virtual ICollection<ProjectAccommodationType> ProjectAccommodationTypes { get; set; }

    /// <summary>Категории комнат проекта — пулы, из которых селятся типы проживания (ADR020)</summary>
    public virtual ICollection<ProjectRoomCategory> ProjectRoomCategories { get; set; }
}
