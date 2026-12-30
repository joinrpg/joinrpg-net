namespace JoinRpg.Domain;

/// <summary>
/// Временная фабрика <see cref="NoAccessToProjectException"/> для мест, где на руках ещё EF-сущность, а не
/// <see cref="ProjectInfo"/>. Удаляется вместе с последним вызовом.
/// </summary>
[Obsolete("Используй конструктор NoAccessToProjectException, принимающий ProjectInfo")]
public static class NoAccessToProjectExceptionFactory
{
    public static NoAccessToProjectException Create(Project project, int? userId, Permission permission = Permission.None)
        // Конструктор, а не приведение из строки: оно проверяет длину, а старые названия бывают любыми.
        => new(new ProjectIdentification(project.ProjectId), new ProjectName(project.ProjectName), userId, permission);
}
