using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Projects;

/// <summary>
/// Общий слой над проектами для x-game-api и MCP-инструментов (ADR012).
/// </summary>
public interface IProjectApiViewService
{
    Task<ProjectFieldsMetadata> GetFieldsMetadata(ProjectIdentification projectId);

    /// <summary>Поля, варианты и дерево групп проекта одним вызовом — для MCP (ADR012 §7) и списка групп в x-game-api.</summary>
    Task<ProjectOverview> GetOverview(ProjectIdentification projectId);

    /// <summary>
    /// Действующие мастера проекта, в том числе скрытые от игроков: список видят только мастера. Контактов в нём нет.
    /// </summary>
    Task<IReadOnlyCollection<ProjectMaster>> GetMasters(ProjectIdentification projectId);

    Task<IEnumerable<ProjectHeader>> GetActiveProjects(UserIdentification userId);

    /// <summary>Проекты, где текущий пользователь — мастер (в отличие от <see cref="GetActiveProjects"/>, который включает и игровые заявки).</summary>
    Task<IEnumerable<ProjectHeader>> ListMasterProjects(UserIdentification userId);
}
