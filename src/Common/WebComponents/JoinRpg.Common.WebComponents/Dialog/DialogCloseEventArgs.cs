namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Аргументы события <see cref="JoinDialog.OnClose"/>.
/// </summary>
public class DialogCloseEventArgs : EventArgs
{
    /// <summary>
    /// Имя (<see cref="DialogButton.Name"/>) нажатой кнопки. Если окно закрыли без кнопки — имя кнопки
    /// отмены, а если её нет — <c>null</c>.
    /// </summary>
    public string? ButtonName { get; internal set; }
}

/// <summary>
/// Аргументы закрытия окна с возможностью его запретить.
/// </summary>
public class DialogClosingEventArgs : DialogCloseEventArgs
{
    /// <summary>
    /// <c>true</c> — окно можно закрыть.
    /// </summary>
    public bool Allow { get; set; }
}
