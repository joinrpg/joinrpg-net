namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Вид сообщения <see cref="JoinMessageDialog"/>: иконка, заголовок и кнопки по умолчанию. Цвет иконки — отдельно,
/// <see cref="JoinMessageDialog.Variation"/>.
/// </summary>
public enum MessageDialogType
{
    /// <summary>Без иконки; заголовок «Сообщение», кнопка «Понятно».</summary>
    None,

    /// <summary>Вопрос; заголовок «Необходимо подтверждение», кнопки «Да» и «Нет».</summary>
    Confirmation,

    /// <summary>Информация; заголовок «Информация», кнопка «Понятно».</summary>
    Information,

    /// <summary>Успех; заголовок «Успех», кнопка «Понятно».</summary>
    Success,

    /// <summary>Предупреждение; заголовок «Внимание», кнопка «Понятно».</summary>
    Alert,

    /// <summary>Ошибка; заголовок «Ошибка», кнопка «Понятно».</summary>
    Fail,
}
