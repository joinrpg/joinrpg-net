using Microsoft.AspNetCore.Components.Web;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Аргументы <see cref="JoinButton.OnClick"/>. Через них обработчик управляет состоянием кнопки после нажатия.
/// </summary>
public class ButtonClickEventArgs : EventArgs
{
    /// <summary>
    /// Что делать с прогрессом, в который кнопка перешла по нажатию (<see cref="JoinButton.AutoProgress"/>), когда
    /// обработчик завершился.
    /// <list type="bullet">
    /// <item><c>null</c> (по умолчанию) — снять прогресс, если кнопка ещё на странице. Исключение — кнопка
    /// <see cref="JoinButton.Submit"/>: её прогресс снимает форма (подробности — там же) или переход на другую страницу.</item>
    /// <item><c>true</c> — снять прогресс в любом случае, в том числе у кнопки без <see cref="JoinButton.AutoProgress"/>.</item>
    /// <item><c>false</c> — оставить кнопку в прогрессе: обработчик уходит со страницы или перезагружает её,
    /// и повторное нажатие до перехода не нужно. Если обработчик выбросил исключение, прогресс всё равно снимается.</item>
    /// </list>
    /// Если родитель держит кнопку в прогрессе через <see cref="JoinButton.InProgress"/> = <c>true</c>, после
    /// обработчика (успешного или нет) прогресс снимает только явное <c>true</c>.
    /// </summary>
    public bool? ExitProgressState { get; set; }

    /// <summary>
    /// <c>true</c> — после обработчика сделать кнопку неактивной до конца её жизни (повторный рендер родителя
    /// этого не снимает). Например, чтобы одноразовое действие не выполнили дважды. Если обработчик выбросил
    /// исключение, не применяется.
    /// </summary>
    public bool EnterDisabledState { get; set; }

    /// <summary>Событие мыши, которым нажали кнопку.</summary>
    public MouseEventArgs? MouseEvent { get; set; }
}
