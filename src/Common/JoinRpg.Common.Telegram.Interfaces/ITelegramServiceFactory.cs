namespace JoinRpg.Common.Telegram;

/// <summary>
/// Единственная точка получения сервисов Telegram-бота. В DI регистрируется только фабрика:
/// <see cref="ITelegramSender"/> и <see cref="ITelegramBotInfoProvider"/> отдельно не регистрируются,
/// поэтому в тестах подменяют фабрику.
/// </summary>
/// <remarks>
/// <para>
/// <c>botKey</c> выбирает бота. <see langword="null"/> или пустая строка — бот по умолчанию.
/// Непустой ключ сравнивается с <see cref="TelegramBotOptions.BotKey"/> ordinal, с учётом регистра.
/// </para>
/// <para>
/// Сейчас поддерживается один бот. Ключ уже есть в сигнатурах, чтобы при переходе на несколько ботов
/// не пришлось менять прикладной код.
/// </para>
/// <para>
/// Возвращаемые сервисы дешёвые и не требуют освобождения. Выключенный бот не считается ошибкой:
/// сервисы создаются, а их методы возвращают результат <c>Disabled</c>.
/// </para>
/// </remarks>
public interface ITelegramServiceFactory
{
    /// <summary>Возвращает сервис отправки сообщений от имени выбранного бота.</summary>
    /// <param name="botKey">Ключ бота; <see langword="null"/> или пустая строка — бот по умолчанию.</param>
    /// <exception cref="ArgumentException">Непустой <paramref name="botKey"/> не совпадает ни с одним настроенным ботом.</exception>
    ITelegramSender GetSender(string? botKey = null);

    /// <summary>Возвращает сервис сведений о выбранном боте и его чатах.</summary>
    /// <param name="botKey">Ключ бота; <see langword="null"/> или пустая строка — бот по умолчанию.</param>
    /// <exception cref="ArgumentException">Непустой <paramref name="botKey"/> не совпадает ни с одним настроенным ботом.</exception>
    ITelegramBotInfoProvider GetBotInfo(string? botKey = null);
}
