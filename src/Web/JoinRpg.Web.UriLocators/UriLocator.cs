namespace JoinRpg.Web.UriLocators;

/// <summary>
/// Единственная реализация URI-локаторов портала — и на сервере, и в WASM (ADR032).
/// </summary>
/// <remarks>
/// <para>
/// Ссылки записаны строками и всегда абсолютные: базовый адрес даёт <see cref="IBaseUriProvider"/>.
/// Что каждая ссылка ведёт в живой action или страницу, проверяет тест маршрутов
/// (<c>UriLocatorRouteTests</c> в <c>JoinRpg.Portal.Test</c>), а без случая там метод не пройдёт
/// тест покрытия.
/// </para>
/// <para>Единая форма ссылок:</para>
/// <list type="bullet">
/// <item>литеральные сегменты пути — в нижнем регистре;</item>
/// <item>ключи query — ровно как имена параметров action или свойств страницы, которые их связывают
/// (свойства — в camelCase);</item>
/// <item>bool в query — <c>true</c>/<c>false</c>;</item>
/// <item>всё, что не целое число, — через <see cref="Uri.EscapeDataString(string)"/>;</item>
/// <item>фрагменты регистрозависимы и пишутся как есть.</item>
/// </list>
/// <para>
/// Класс разложен partial-файлами по областям (<c>UriLocator.Plots.cs</c> и т. п.); каждый файл
/// объявляет свои интерфейсы. Регистрирует его <see cref="UriLocatorRegistration.AddUriLocator"/>.
/// </para>
/// </remarks>
public sealed partial class UriLocator(IBaseUriProvider baseUriProvider)
{
    private Uri Link(string relative) => new(baseUriProvider.BaseUri, relative);

    private static string Escape(object value) => Uri.EscapeDataString(value.ToString() ?? "");
}
