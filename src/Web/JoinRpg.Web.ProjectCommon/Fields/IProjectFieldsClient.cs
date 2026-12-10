namespace JoinRpg.Web.ProjectCommon.Fields;

public interface IProjectFieldsClient
{
    /// <summary>
    /// Все поля проекта, включая удалённые (<see cref="ProjectFieldDto.IsActive"/> = false): удалённое поле
    /// может быть уже выбрано, и его надо показать. Отфильтровать их — дело потребителя.
    /// </summary>
    Task<List<ProjectFieldDto>> GetProjectFields(ProjectIdentification projectId);
}
