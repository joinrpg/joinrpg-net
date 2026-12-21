using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.Telegram;

/// <summary>
/// Готовит произвольный HTML к отправке с <see cref="TelegramTextFormat.Html"/>. Регистрируется в DI
/// напрямую, без фабрики: от бота не зависит и потокобезопасен.
/// </summary>
public interface ITelegramHtmlPreparer
{
    /// <summary>
    /// Оставляет только поддерживаемые Telegram теги и сокращает видимый текст до 4096 символов,
    /// не разрывая разметку.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Длина считается в UTF-16 code units, как в Telegram Bot API: видимый текст после декодирования
    /// entities, включая добавляемый при сокращении суффикс <c>...</c>. Символ вне BMP (например,
    /// эмодзи) занимает две единицы и при сокращении не разрывается. Спойлеры и <c>tg-emoji</c>
    /// не сохраняются.
    /// </para>
    /// <para>
    /// Блочные теги заменяет текстом: абзацы и списки отделяет пустой строкой, пункты списков
    /// получают маркер «• » или номер, <c>&lt;br&gt;</c> становится переносом строки.
    /// </para>
    /// <para>
    /// Принимает уже полностью собранный HTML: конкатенация результата с другими фрагментами снова
    /// может дать невалидную для Telegram разметку или превысить лимит. PlainText и MarkdownV2
    /// метод не обрабатывает.
    /// </para>
    /// </remarks>
    /// <param name="html">Исходный HTML, например отрендеренный Markdown.</param>
    /// <returns>HTML, который можно передать в <see cref="TelegramOutgoingMessage.Text"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="html"/> равен <see langword="null"/>.</exception>
    TelegramHtmlString Prepare(string html);
}
