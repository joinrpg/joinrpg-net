namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Пресет <see cref="JoinButton"/>: подпись, иконка, подпись прогресса и цветовой вариант по умолчанию.
/// Явные <see cref="JoinButton.Label"/>, <see cref="JoinButton.Icon"/>, <see cref="JoinButton.ProgressLabel"/>
/// и <see cref="JoinButton.Variation"/> переопределяют значения пресета.
/// </summary>
public enum ButtonPreset
{
    /// <summary>Без пресета: подпись или иконку задают параметры кнопки.</summary>
    None,
    /// <summary>«Добавить» с иконкой добавления.</summary>
    Add,
    /// <summary>«ОК».</summary>
    Ok,
    /// <summary>«Да».</summary>
    Yes,
    /// <summary>«Нет».</summary>
    No,
    /// <summary>«Отменить».</summary>
    Cancel,
    /// <summary>«Создать», зелёная.</summary>
    Create,
    /// <summary>«Удалить», красная.</summary>
    Delete,
    /// <summary>«Скачать».</summary>
    Download,
    /// <summary>«Обновить».</summary>
    Update,
    /// <summary>«Скрыть», голубая.</summary>
    Hide,
    /// <summary>«Напечатать».</summary>
    Print,
    /// <summary>«Написать» (письмо).</summary>
    Email,
    /// <summary>«Восстановить» удалённое или скрытое, зелёная.</summary>
    Restore,
    /// <summary>«Опубликовать», зелёная.</summary>
    Publish,
    /// <summary>«Копировать».</summary>
    Copy,
    /// <summary>Иконка «вверх» без подписи.</summary>
    Up,
    /// <summary>Иконка «вниз» без подписи.</summary>
    Down,
    /// <summary>«Изменить».</summary>
    Edit,
    /// <summary>«Настройки».</summary>
    Setup,
    /// <summary>«Сохранить», зелёная.</summary>
    Save,
    /// <summary>«Понятно».</summary>
    Understand,
    /// <summary>«Выйти», красная.</summary>
    Logout,
    /// <summary>«Войти», зелёная.</summary>
    Login,
    /// <summary>«ВКонтакте» — вход через ВКонтакте, голубая.</summary>
    Vkontakte,
    /// <summary>«Отвязать», голубая.</summary>
    Unlink,
    /// <summary>«Привязать», голубая.</summary>
    Link,
    /// <summary>«Заявка», зелёная.</summary>
    Claim,
    /// <summary>«Заявиться» — горячая заявка, оранжевая.</summary>
    HotClaim,
    /// <summary>«Профиль», голубая.</summary>
    Profile,
    /// <summary>«Отослать донат», зелёная.</summary>
    Donate,
    /// <summary>«Переместить».</summary>
    Sort,
    /// <summary>«В архив» — отправить в архив, оранжевая.</summary>
    Archive,
}
