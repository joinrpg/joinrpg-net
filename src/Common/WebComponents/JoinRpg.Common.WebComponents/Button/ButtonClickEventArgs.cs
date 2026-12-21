using Microsoft.AspNetCore.Components.Web;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Аргументы <see cref="JoinButton.OnClick"/>. Через них обработчик управляет состоянием кнопки после нажатия.
/// </summary>
public class ButtonClickEventArgs : EventArgs
{
    /// <summary>
    /// <c>true</c> — после обработчика выйти из состояния прогресса, в которое кнопка перешла по нажатию
    /// (<see cref="JoinButton.AutoProgress"/>). Иначе кнопка остаётся в прогрессе — например, до перехода на другую страницу.
    /// </summary>
    public bool? ExitProgressState { get; set; }

    /// <summary>
    /// <c>true</c> — после обработчика сделать кнопку неактивной до конца её жизни (повторный рендер родителя
    /// этого не снимает). Например, чтобы одноразовое действие не выполнили дважды.
    /// </summary>
    public bool EnterDisabledState { get; set; }

    /// <summary>Событие мыши, которым нажали кнопку.</summary>
    public MouseEventArgs? MouseEvent { get; set; }
}
