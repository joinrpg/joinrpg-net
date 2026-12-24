namespace JoinRpg.Common.Postbox;

/// <summary>Настройки Yandex Cloud Postbox из секции конфигурации <c>Postbox</c>.</summary>
/// <remarks>
/// При <see cref="Enabled"/>=<see langword="true"/> обязательны <see cref="Endpoint"/>, <see cref="AccessKey"/>
/// и <see cref="SecretKey"/>: без них приложение с хостом не запустится.
/// </remarks>
public class PostboxOptions
{
    /// <summary>Адрес API, для Yandex Cloud — <c>https://postbox.cloud.yandex.net</c>.</summary>
    public string? Endpoint { get; set; }

    /// <summary>Идентификатор статического ключа доступа сервисного аккаунта.</summary>
    public string? AccessKey { get; set; }

    /// <summary>Секретная часть статического ключа доступа.</summary>
    public string? SecretKey { get; set; }

    /// <summary>
    /// Включена ли отправка, по умолчанию — да. Выключенная отправка не ходит в сеть и возвращает
    /// <see cref="SendingResult.Skipped"/>.
    /// </summary>
    public bool Enabled { get; set; } = true;
}
