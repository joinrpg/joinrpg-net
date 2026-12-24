using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>Управление прогрессом кнопки <see cref="JoinButton.Submit"/> из обработчика отправки формы.</summary>
public static class EditContextSubmitProgressExtensions
{
    /// <summary>
    /// Оставить кнопку <see cref="JoinButton.Submit"/>, которая отправила форму, в прогрессе после того, как
    /// обработчик отправки (<see cref="JoinEditForm.OnValidSubmit"/> или <see cref="JoinEditForm.OnSubmit"/>)
    /// завершится. Вызывать на пути, где обработчик уходит со страницы или перезагружает её:
    /// <c>NavigateTo(..., forceLoad: true)</c>, <c>Refresh(forceReload: true)</c> и т. п., — иначе до перехода
    /// кнопку можно нажать второй раз. Повторная отправка формы до ухода со страницы тоже игнорируется.
    /// </summary>
    /// <remarks>
    /// Пометка действует только на текущую отправку. Если обработчик выбросил исключение, прогресс снимается
    /// всё равно. Вызывать, только если форма после этого будет уничтожена (полная загрузка страницы или уход
    /// на другую страницу без Blazor-роутера, как у островов): форма блокирует новые отправки до конца своей жизни,
    /// и если переход не состоялся (переход внутри приложения с роутером на тот же компонент, отмена через
    /// <c>NavigationLock</c>), отправить её снова будет нельзя до перезагрузки. Вне обработчика отправки интерактивной <see cref="JoinEditForm"/> (голый <c>EditForm</c>,
    /// статический режим) ничего не делает.
    /// </remarks>
    /// <param name="editContext">Контекст формы, который обработчик получил параметром (или передал форме сам).</param>
    public static void KeepSubmitProgress(this EditContext editContext)
    {
        ArgumentNullException.ThrowIfNull(editContext);
        JoinEditFormSubmitScope.KeepProgress(editContext);
    }
}
