using JoinRpg.DataModel;

namespace JoinRpg.Data.Interfaces;

public interface IProjectRepository : IDisposable
{
    [Obsolete("Используйте IProjectMetadataRepository.GetProjectMetadata")]
    Task<Project> GetProjectAsync(int project);

    /// <summary>
    /// Отдаёт EF-граф проекта, который нужен <c>JoinrpgMarkdownLinkRenderer</c> для директив
    /// вида <c>%персонаж</c>, <c>%группа</c>, <c>%список</c>: персонажей проекта с их заявками,
    /// игроками утверждённых заявок (их контакты печатает <c>%список</c>/<c>%контакты</c>) и группы.
    /// Без него рендеринг грузит их лениво, по одному на персонажа (#4992).
    /// </summary>
    /// <remarks>
    /// Метод существует только потому, что рендерер markdown завязан на EF-сущность <c>Project</c>,
    /// и уйдёт вместе с этой завязкой — см. #4923.
    ///
    /// Единственный вызывающий — <c>JoinrpgMarkdownLinkRendererFactory</c>. Напрямую из
    /// контроллеров и вьюмоделей звать его не нужно: они получают готовый <c>ILinkRenderer</c>,
    /// а знание о том, какие данные рендереру нужны, живёт в фабрике.
    ///
    /// Раньше эту загрузку молча делал <c>IPlotRepository.GetPlotFolderAsync</c> — из-за чего её
    /// платили и те страницы сюжетов, которым она не нужна.
    /// </remarks>
    Task<Project> GetProjectForMarkdownRendering(ProjectIdentification projectId);

    Task<CharacterGroup?> GetGroupAsync(CharacterGroupIdentification characterGroupId);

    Task<CharacterGroup?> LoadGroupWithTreeAsync(int projectId, int? characterGroupId = null);

    Task<IList<CharacterGroup>> LoadGroups(IReadOnlyCollection<CharacterGroupIdentification> groupIds);

    Task<Project> GetProjectWithFinances(int projectid);
    Task<Project> GetProjectForFinanceSetup(int projectid);

    /// <summary>Токен мастера для выгрузки сводки по деньгам без входа на сайт; <c>null</c>, если он не мастер проекта.</summary>
    Task<Guid?> GetMasterExportToken(ProjectIdentification projectId, UserIdentification userId);

    /// <summary>Выдан ли токен выгрузки активному мастеру проекта.</summary>
    Task<bool> IsActiveMasterExportToken(ProjectIdentification projectId, Guid token);

    Task<ICollection<Character>> GetCharacterByGroups(IReadOnlyCollection<CharacterGroupIdentification> characterGroupIds);

    /// <summary>
    /// Даты последнего обновления для указанных проектов. Проекты без строк активности
    /// в словарь не попадают (семантика inner join).
    /// </summary>
    Task<IReadOnlyDictionary<ProjectIdentification, DateOnly>> GetLastUpdateDates(
        IReadOnlyCollection<ProjectIdentification> projectIds);

    /// <summary>
    /// Get projects not active since
    /// </summary>
    /// <returns></returns>
    Task<IReadOnlyCollection<ProjectWithUpdateDateDto>> GetStaleProjects(DateTime inActiveSince);

    /// <summary>
    /// Все заблокированные проекты (ADR023), независимо от даты последнего обновления.
    /// </summary>
    Task<IReadOnlyCollection<ProjectWithUpdateDateDto>> GetBlockedProjects();

    /// <summary>
    /// Пользователи, оставившие следы мастерства в проекте — комментарии в заявках «как мастер»
    /// (<c>IsCommentByPlayer = false</c>), своя касса (тип оплаты), переводы между мастерами, —
    /// у которых в этом проекте нет записи <c>ProjectAcl</c> ни в каком статусе (ADR019, §6).
    /// </summary>
    Task<IReadOnlyCollection<FormerMasterCandidate>> GetFormerMasterCandidates();

    /// <summary>
    /// Проекты грузятся всегда относительно какого-то пользователя.
    /// Даже в тех местах, где речь не идет про доступ — нужно всегда сортировать «мои» проекты вперед
    /// </summary>
    Task<ProjectPersonalizedInfo[]> GetPersonalizedProjectsBySpecification(PersonalizedProjectListSpecification projectListSpecification);

    /// <summary>
    /// Без учета данных о доступе к проектам и наличия заявки, более быстрый метод
    /// </summary>
    Task<ProjectShortInfo[]> GetProjectsBySpecification(ProjectListSpecification projectListSpecification);

    /// <summary>
    /// Проверяет, что из БД грузится хотя бы один активный проект. Дешёвая версия
    /// <see cref="GetProjectsBySpecification(ProjectListSpecification)"/> для health-чеков:
    /// не строит агрегат дат обновления по всем проектам.
    /// </summary>
    Task<bool> HasActiveProjects();

    /// <summary>
    /// Проекты грузятся всегда относительно какого-то пользователя.
    /// Даже в тех местах, где речь не идет про доступ — нужно всегда сортировать «мои» проекты вперед
    /// </summary>
    Task<ProjectPersonalizedInfo[]> GetProjectsByIds(UserIdentification? userId, ProjectIdentification[] ids);

    /// <summary>
    /// Публичные проекты, открытые для рекламы горячих ролей (принимают заявки), имеющие хотя бы одну
    /// горячую роль и обновлявшиеся за последние две недели, с их
    /// <see cref="ProjectAdvertisementCandidate.ActiveClaimsCount"/> для взвешивания по ADR010 §4.
    /// </summary>
    /// <param name="regions">
    /// Фильтр по регионам: когда задан, кандидатами являются только проекты с будущей активной карточкой
    /// КогдаИгры со статусом Ок в одном из этих регионов. null — без фильтра (все регионы).
    /// </param>
    Task<IReadOnlyCollection<ProjectAdvertisementCandidate>> GetPublicProjectsOpenForHotRoleAdvertisement(IReadOnlySet<Region>? regions = null);

    /// <summary>
    /// Публичные проекты, принимающие заявки, у которых дата первого открытия приёма заявок
    /// (<see cref="DataModel.Project.ClaimsOpenedDate"/>) не старше недели, и которые обновлялись
    /// за последние две недели. Проекты, заявки в которых ни разу не открывались (дата не задана),
    /// не считаются недавно открывшимися.
    /// </summary>
    /// <param name="regions">Фильтр по регионам — см. <see cref="GetPublicProjectsOpenForHotRoleAdvertisement"/>.</param>
    Task<IReadOnlyCollection<ProjectAdvertisementCandidate>> GetPublicProjectsOpenedForClaimsInLastWeek(IReadOnlySet<Region>? regions = null);
}

public record ProjectListSpecification(ProjectListCriteria Criteria, bool LoadArchived)
{

    public static ProjectListSpecification ActiveProjectsWithSchedule { get; } = new ProjectListSpecification(ProjectListCriteria.HasSchedule, LoadArchived: false);

    public static ProjectListSpecification ActiveProjectsWithoutKogdaIgra { get; } = new ProjectListSpecification(ProjectListCriteria.KogdaIgraMissing, LoadArchived: false);

    public static ProjectListSpecification All { get; } = new ProjectListSpecification(ProjectListCriteria.All, LoadArchived: true);

    public static ProjectListSpecification Active { get; } = new ProjectListSpecification(ProjectListCriteria.All, LoadArchived: false);

    public static ProjectListSpecification ActivePublic { get; } = new ProjectListSpecification(ProjectListCriteria.Public, LoadArchived: false);

    public static ProjectListSpecification AllPublic { get; } = new ProjectListSpecification(ProjectListCriteria.Public, LoadArchived: true);
    public static PersonalizedProjectListSpecification AllProjectsWithMasterAccess(UserIdentification userId)
    => new(ProjectListCriteria.MasterAccess, LoadArchived: true, userId);

    /// <summary>
    /// Проекты, где пользователь мастер, — для его профиля. Непубличное мастерство (ADR019, §3) видно только
    /// мастерам того же проекта, включая самого хозяина профиля: смотрящего задаёт
    /// <see cref="PersonalizedProjectListSpecification.PersonalizedFor"/>.
    /// </summary>
    public static PersonalizedProjectListSpecification MasterProjectsForProfile(UserIdentification userId)
        => new(ProjectListCriteria.MasterAccessVisibleToViewer, LoadArchived: true, userId);

    public static PersonalizedProjectListSpecification ActiveProjectsWithGrantMasterAccess(UserIdentification userId)
        => new(ProjectListCriteria.MasterGrantAccess, LoadArchived: false, userId);

    public static PersonalizedProjectListSpecification ActiveProjectsWithManageClaimsAccess(UserIdentification userId)
        => new(ProjectListCriteria.MasterManageClaimsAccess, LoadArchived: false, userId);
    public static PersonalizedProjectListSpecification MyActiveProjects(UserIdentification userId)
        => new(ProjectListCriteria.MasterOrActiveClaim, LoadArchived: false, userId);

    public static PersonalizedProjectListSpecification MyAllProjects(UserIdentification userId)
        => new(ProjectListCriteria.MasterOrActiveClaim, LoadArchived: true, userId);
    public static PersonalizedProjectListSpecification ForCloning(UserIdentification userId)
        => new(ProjectListCriteria.ForCloning, LoadArchived: true, userId);
    public static PersonalizedProjectListSpecification ActiveWithMyMasterAccess(UserIdentification userId)
        => new(ProjectListCriteria.MasterAccess, LoadArchived: false, userId);
}

public record PersonalizedProjectListSpecification(ProjectListCriteria Criteria, bool LoadArchived, UserIdentification UserId)
    : ProjectListSpecification(Criteria, LoadArchived)
{
    /// <summary>
    /// Пользователь, относительно которого считается персонализация («мой проект», «мои заявки»).
    /// По умолчанию — тот же, по которому идет отбор проектов.
    /// В чужом профиле это разные люди: отбираем проекты хозяина профиля,
    /// а персонализируем под того, кто смотрит (возможно, анонима).
    /// </summary>
    public UserIdentification? PersonalizeForUser { get; private init; } = UserId;

    /// <summary>
    /// Считать персонализацию относительно другого пользователя (или анонима, если null)
    /// </summary>
    public PersonalizedProjectListSpecification PersonalizedFor(UserIdentification? userId)
        => this with { PersonalizeForUser = userId };
}

public enum ProjectListCriteria { MasterAccess, MasterOrActiveClaim, ForCloning, HasSchedule, KogdaIgraMissing, MasterGrantAccess, MasterManageClaimsAccess, All, Public, MasterAccessVisibleToViewer };
