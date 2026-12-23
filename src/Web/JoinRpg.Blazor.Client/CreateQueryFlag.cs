using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace JoinRpg.Blazor.Client;

/// <summary>
/// Параметр <c>?create=1</c> страниц статей бюджета: кнопки «Новый расход»/«Новый доход» на сводке
/// по деньгам ведут на страницу с ним, и диалог создания открывается сразу после загрузки.
/// </summary>
internal static class CreateQueryFlag
{
    /// <summary>Есть ли в адресе страницы параметр <c>create</c>.</summary>
    public static bool IsRequested(NavigationManager navigationManager)
    {
        var query = new Uri(navigationManager.Uri).Query.TrimStart('?');
        return query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Any(parameter => parameter.Split('=', 2)[0] == "create");
    }

    /// <summary>
    /// Параметр выполнил свою задачу: убираем его из адреса, чтобы F5 не открывал диалог заново.
    /// Остров отрисован без Blazor Router, и NavigationManager тут не годится: NavigateTo перезагрузил
    /// бы страницу целиком (замерено, ADR027 §5). Пишем адрес напрямую через history.replaceState:
    /// ни событий навигации, ни перезагрузки.
    /// </summary>
    public static async Task CleanFromAddress(NavigationManager navigationManager, IJSRuntime js)
    {
        var cleanPath = new Uri(navigationManager.Uri).AbsolutePath;
        try
        {
            await js.InvokeVoidAsync("history.replaceState", null, "", cleanPath).AsTask();
        }
        catch (JSDisconnectedException)
        {
            // Circuit уже закрыт — чистить адрес некому.
        }
    }
}
