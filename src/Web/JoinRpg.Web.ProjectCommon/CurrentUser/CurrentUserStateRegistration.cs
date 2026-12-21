using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Web.ProjectCommon.CurrentUser;

public static class CurrentUserStateRegistration
{
    /// <summary>
    /// WASM-сторона: <see cref="CurrentUserState"/> и <see cref="CurrentProjectAccessState"/>,
    /// восстановленные из состояния, которое сервер записал в HTML страницы.
    /// </summary>
    /// <remarks>
    /// Singleton, а не scoped: восстановление берёт сервисы из корневого контейнера, и scoped-регистрация
    /// падает с <c>DirectScopedResolvedFromRootException</c> — молча для сервера, но ни один остров на
    /// странице не стартует. В WASM scoped и так живёт всё время приложения.
    /// </remarks>
    public static IServiceCollection AddCurrentUserStateClient(this IServiceCollection services)
    {
        _ = services.AddSingleton<CurrentUserState>();
        _ = services.AddSingleton<CurrentProjectAccessState>();
        // Не метод расширения — вызывается как статический
        _ = RegisterPersistentComponentStateServiceCollectionExtensions
            .AddPersistentServiceRegistration<CurrentUserState>(services, RenderMode.InteractiveWebAssembly);
        _ = RegisterPersistentComponentStateServiceCollectionExtensions
            .AddPersistentServiceRegistration<CurrentProjectAccessState>(services, RenderMode.InteractiveWebAssembly);
        return services;
    }
}
