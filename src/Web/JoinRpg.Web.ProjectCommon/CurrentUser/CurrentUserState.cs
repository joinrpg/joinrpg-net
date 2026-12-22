using JoinRpg.Common.PrimitiveTypes.Users;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Web.ProjectCommon.CurrentUser;

/// <summary>
/// Текущий пользователь для островов — без отдельного запроса к серверу.
/// </summary>
/// <remarks>
/// Сервер заполняет его из <c>ICurrentUserAccessor</c> при рендере страницы, состояние уезжает в HTML
/// через <see cref="PersistentComponentState"/>, в WASM восстанавливается. Снимок на момент загрузки
/// страницы: проверка прав по-прежнему на сервере. Как подключить — docs/island-current-user.md.
/// </remarks>
public sealed class CurrentUserState
{
    /// <summary>Текущий пользователь; null — аноним.</summary>
    [PersistentState]
    public UserInfoHeader? User { get; set; }

    /// <summary>
    /// Администратор сайта. Права мастера в проекте не даёт и не подразумевает — они в
    /// <see cref="CurrentProjectAccessState"/>. У анонима всегда false.
    /// </summary>
    [PersistentState]
    public bool IsAdmin { get; set; }
}
