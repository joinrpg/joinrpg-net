namespace JoinRpg.Web.ProjectCommon.Projects;

/// <summary>Ссылки административных действий над проектом.</summary>
public interface IProjectAdminUriLocator
{
    /// <summary>Снятие блокировки проекта (ADR023).</summary>
    Uri GetUnblockUri(ProjectIdentification projectId);
}
