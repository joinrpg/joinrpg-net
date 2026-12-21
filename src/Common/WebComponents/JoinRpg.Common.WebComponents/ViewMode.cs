namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Как показывать ссылку на объект (пользователя, персонажа, группу) с учётом прав смотрящего.
/// </summary>
public enum ViewMode
{
    /// <summary>Обычная ссылка.</summary>
    Show,
    /// <summary>Ссылка с подсветкой: объект скрыт от игроков, но смотрящему (мастеру) виден.</summary>
    ShowAsPrivate,
    /// <summary>Объект скрыт от смотрящего: вместо ссылки — заглушка без имени.</summary>
    Hide,
    /// <summary>
    /// Объекта больше нет (например, пользователь удалён). Показываем пояснение вместо ссылки.
    /// В отличие от <see cref="Hide"/>, тут дело не в правах: показывать просто нечего.
    /// </summary>
    Deleted
}

/// <summary>
/// Выбор <see cref="ViewMode"/> по публичности объекта и правам смотрящего.
/// </summary>
public static class ViewModeSelector
{
    /// <summary>
    /// Публичный объект — <see cref="ViewMode.Show"/>; скрытый — <see cref="ViewMode.ShowAsPrivate"/>
    /// тому, кто видит скрытое, и <see cref="ViewMode.Hide"/> остальным.
    /// </summary>
    public static ViewMode Create(bool isPublic, bool canViewPrivate)
    {
        return (isPublic, canViewPrivate) switch
        {
            (true, _) => ViewMode.Show,
            (false, true) => ViewMode.ShowAsPrivate,
            (false, false) => ViewMode.Hide,
        };
    }
}
