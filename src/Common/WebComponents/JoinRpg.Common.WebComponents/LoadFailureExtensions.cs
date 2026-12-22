using Microsoft.Extensions.Logging;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Первичная загрузка данных острова (в <c>OnInitializedAsync</c>) с понятной пользователю ошибкой.
/// Без неё отказ сервера или сбой оставляют остров в «Идёт загрузка…» навсегда либо роняют его
/// в общую плашку Blazor: сервер при этом отвечает 200, и в логах сайта ничего не видно.
/// </summary>
public static class LoadFailureExtensions
{
    /// <summary>Текст сбоя загрузки, у которого нет объяснения для пользователя.</summary>
    public const string UnknownFailureMessage = "Не удалось загрузить данные. Обновите страницу и попробуйте ещё раз.";

    /// <summary>
    /// Выполняет загрузку и возвращает <c>null</c>, если она удалась, иначе — текст ошибки для
    /// <see cref="JoinErrorMessage"/>. Отказ сервера (<see cref="ServerProblemException"/>) —
    /// «Не удалось загрузить: причина», без записи в лог; любое другое исключение пишется в лог
    /// как ошибка, а пользователь видит <see cref="UnknownFailureMessage"/>.
    /// </summary>
    /// <param name="logger">Лог компонента: по его категории видно, какой остров не загрузился.</param>
    /// <param name="load">Загрузка: запрос к серверу и разбор ответа.</param>
    public static async Task<string?> TryLoadAsync(this ILogger logger, Func<Task> load)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(load);
        try
        {
            await load();
            return null;
        }
        catch (ServerProblemException exception)
        {
            return $"Не удалось загрузить: {exception.Message}";
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Сбой первичной загрузки данных компонента");
            return UnknownFailureMessage;
        }
    }
}
