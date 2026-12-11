namespace JoinRpg.Web.Schedule;

/// <summary>
/// Ссылки на страницы расписания проекта. Реализация одна на сервер и WASM — <c>UriLocator</c>
/// в <c>JoinRpg.Web.UriLocators</c> (ADR032); что ссылки ведут в нужные action'ы, проверяет
/// <c>UriLocatorRouteTests</c>.
/// </summary>
public interface IScheduleUriLocator
{
    /// <summary>
    /// Расписание в обычном виде — внутри общего layout сайта, с меню проекта.
    /// </summary>
    Uri GetScheduleUri(ProjectIdentification projectId);

    /// <summary>
    /// Расписание в формате iCal — ссылка для подписки в календаре.
    /// </summary>
    Uri GetIcalUri(ProjectIdentification projectId);

    /// <summary>
    /// Расписание во весь экран — без меню сайта, для проектора на площадке.
    /// </summary>
    Uri GetFullScreenUri(ProjectIdentification projectId);
}
