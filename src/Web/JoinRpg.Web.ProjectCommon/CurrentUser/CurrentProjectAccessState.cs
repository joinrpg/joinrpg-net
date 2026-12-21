using Microsoft.AspNetCore.Components;

namespace JoinRpg.Web.ProjectCommon.CurrentUser;

/// <summary>
/// Права текущего пользователя в проекте страницы — для островов, без отдельного запроса к серверу.
/// </summary>
/// <remarks>
/// Только права уровня проекта (мастер ли, какие права у мастера): ими острову решать, какие кнопки
/// показывать. Права, зависящие от данных (своя ли запись, в каком она статусе), считает сервер и
/// отдаёт флагами в DTO. Снимок на момент загрузки страницы: проверка прав по-прежнему на сервере.
/// Как подключить — docs/island-current-user.md.
/// </remarks>
public sealed class CurrentProjectAccessState
{
    /// <summary>
    /// Права в проекте страницы; null — прав нет: страница не относится к проекту, проект не найден, это
    /// страница ошибки (в том числе отказ в доступе) или загрузить метаданные не удалось.
    /// </summary>
    [PersistentState]
    public ProjectAccessDto? Access { get; set; }

    /// <summary>
    /// Есть ли у текущего пользователя право <paramref name="permission"/> в проекте
    /// <paramref name="projectId"/>; с <see cref="Permission.None"/> — мастер ли он. Как
    /// <see cref="ProjectInfo.HasMasterAccess"/> на сервере.
    /// </summary>
    /// <remarks>Права другого проекта, чем у страницы, неизвестны — false.</remarks>
    public bool HasMasterAccess(ProjectIdentification projectId, Permission permission = Permission.None)
        => Access is { } access && access.ProjectId == projectId && access.Permissions.Contains(permission);
}
