using JoinRpg.Web.ProjectCommon.Projects;

namespace JoinRpg.Web.AdminTools;

public record ProblemProjectsViewModel(
    IReadOnlyList<ProblemProjectViewModel> Blocked,
    IReadOnlyList<ProblemProjectViewModel> Stale);

/// <param name="KogdaIgraGameDate">Дата игры по наиболее поздней карточке КогдаИгры. Null — привязки к КогдаИгре нет.</param>
public record ProblemProjectViewModel(
    ProjectIdentification ProjectId,
    string ProjectName,
    DateTime LastUpdated,
    DateOnly? KogdaIgraGameDate) : IProjectLinkViewModel;
