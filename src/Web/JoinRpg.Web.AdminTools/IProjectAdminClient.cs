namespace JoinRpg.Web.AdminTools;

public interface IProjectAdminClient
{
    /// <summary>
    /// Закрыть проект от имени администратора. Сюжет не публикуется: администратор не вправе раскрывать чужой сюжет.
    /// </summary>
    Task CloseProject(ProjectIdentification projectId);
}
