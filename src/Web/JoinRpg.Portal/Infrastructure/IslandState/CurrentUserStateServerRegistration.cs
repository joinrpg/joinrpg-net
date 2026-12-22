using JoinRpg.Interfaces;
using JoinRpg.Web.ProjectCommon.CurrentUser;
using Microsoft.AspNetCore.Components.Web;

namespace JoinRpg.Portal.Infrastructure.IslandState;

public static class CurrentUserStateServerRegistration
{
    /// <summary>
    /// Серверная сторона <see cref="CurrentUserState"/> и <see cref="CurrentProjectAccessState"/>: состояние
    /// заполняется на запрос и уезжает в HTML страницы для WASM-островов. Права в проекте заполняет
    /// <see cref="CurrentProjectAccessResultFilter"/> — его надо добавить в фильтры MVC.
    /// </summary>
    /// <remarks>
    /// Для островов без пререндеринга нужен <c>persist-mode="WebAssembly"</c> у
    /// <c>&lt;persist-component-state /&gt;</c> в макете: без него состояние в HTML пишется, только если
    /// на странице есть пререндеренный компонент.
    /// </remarks>
    public static IRazorComponentsBuilder AddCurrentUserStateServer(this IRazorComponentsBuilder builder)
    {
        _ = builder.Services.AddScoped(sp => CreateCurrentUserState(sp.GetRequiredService<ICurrentUserAccessor>()));
        _ = builder.Services.AddScoped<CurrentProjectAccessState>();

        return builder
            .RegisterPersistentService<CurrentUserState>(RenderMode.InteractiveWebAssembly)
            .RegisterPersistentService<CurrentProjectAccessState>(RenderMode.InteractiveWebAssembly);
    }

    /// <summary>Состояние текущего пользователя из <see cref="ICurrentUserAccessor"/> (с учётом имперсонации).</summary>
    public static CurrentUserState CreateCurrentUserState(ICurrentUserAccessor currentUserAccessor)
    {
        if (currentUserAccessor.UserIdOrDefault is null)
        {
            return new CurrentUserState();
        }
        return new CurrentUserState
        {
            User = currentUserAccessor.ToUserInfoHeader(),
            IsAdmin = currentUserAccessor.IsAdmin,
        };
    }
}
