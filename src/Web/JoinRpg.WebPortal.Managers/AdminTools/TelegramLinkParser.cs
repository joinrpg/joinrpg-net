using System.Globalization;
using JoinRpg.Web.AdminTools.Advertisement;

namespace JoinRpg.WebPortal.Managers.AdminTools;

/// <summary>
/// Разобранная ссылка на канал, чат, сообщение или тему Telegram. Чат задан либо id (ссылки <c>t.me/c/…</c>),
/// либо username.
/// </summary>
/// <param name="First">Первое число после чата: номер сообщения или темы.</param>
/// <param name="Second">Второе число после чата: номер сообщения в теме.</param>
/// <param name="Thread">Тема из параметра <c>?thread=</c>.</param>
internal sealed record TelegramLink(TelegramChatId? ChatId, string? Username, int? First, int? Second, int? Thread);

/// <summary>
/// Разбирает ссылки <c>t.me</c> и chat id: <c>-1001234567890</c>, <c>-12345</c>, <c>@username</c>, <c>t.me/username</c>, <c>t.me/username/42</c>,
/// <c>t.me/username/42/100</c>, <c>t.me/c/1234567890/42</c>, <c>t.me/c/1234567890/42/100</c>, <c>?thread=42</c>.
/// </summary>
internal static class TelegramLinkParser
{
    private static readonly HashSet<string> Hosts = ["t.me", "www.t.me", "telegram.me", "www.telegram.me", "telegram.dog"];

    /// <summary>Сдвиг id закрытых супергрупп и каналов: в ссылке <c>t.me/c/1234567890</c> — чат <c>-1001234567890</c>.</summary>
    private const long ChannelIdOffset = 1_000_000_000_000;

    /// <exception cref="PostingChannelActionRefusedException">Это не ссылка на чат Telegram.</exception>
    public static TelegramLink Parse(string? input)
    {
        var text = input?.Trim() ?? "";
        // У обычной (не супер-) группы нет ни username, ни ссылок на сообщения — её задают числовым chat id.
        // Id групп и каналов отрицательные, положительные — пользователи
        if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var rawChatId))
        {
            return rawChatId < 0 ? new TelegramLink(new TelegramChatId(rawChatId), null, null, null, null) : throw NotALink();
        }
        if (text.StartsWith('@'))
        {
            return IsUsername(text[1..]) ? new TelegramLink(null, text[1..], null, null, null) : throw NotALink();
        }

        if (!text.Contains("://", StringComparison.Ordinal))
        {
            text = "https://" + text;
        }
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || !Hosts.Contains(uri.Host))
        {
            throw NotALink();
        }

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).AsSpan();
        if (segments.Length > 0 && (segments[0].StartsWith('+') || segments[0] == "joinchat"))
        {
            throw new PostingChannelActionRefusedException(
                "Ссылка-приглашение не подходит: по ней нельзя узнать чат. Дайте ссылку на сообщение в чате или на тему");
        }
        // t.me/s/username — веб-превью канала
        if (segments.Length > 0 && segments[0] == "s")
        {
            segments = segments[1..];
        }

        TelegramChatId? chatId = null;
        string? username = null;
        if (segments.Length >= 2 && segments[0] == "c" && TryParsePositive(segments[1], out long internalId)
            && internalId < ChannelIdOffset)
        {
            chatId = new TelegramChatId(-(ChannelIdOffset + internalId));
            segments = segments[2..];
        }
        else if (segments.Length >= 1 && IsUsername(segments[0]))
        {
            username = segments[0];
            segments = segments[1..];
        }
        else
        {
            throw NotALink();
        }

        if (segments.Length > 2)
        {
            throw NotALink();
        }
        var numbers = new int?[2];
        for (var i = 0; i < segments.Length; i++)
        {
            numbers[i] = TryParsePositive(segments[i], out int number) ? number : throw NotALink();
        }

        return new TelegramLink(chatId, username, numbers[0], numbers[1], GetThreadParameter(uri.Query));
    }

    private static int? GetThreadParameter(string query)
    {
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && parts[0] == "thread" && TryParsePositive(parts[1], out int thread))
            {
                return thread;
            }
        }
        return null;
    }

    // Username в Telegram: латиница, цифры и подчёркивание, от 4 (коллекционные) до 32 символов
    private static bool IsUsername(string value)
        => value.Length is >= 4 and <= 32 && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    private static bool TryParsePositive(string value, out long number)
        => long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0;

    private static bool TryParsePositive(string value, out int number)
        => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0;

    private static PostingChannelActionRefusedException NotALink()
        => new("Не похоже на ссылку на канал или чат Telegram. Подойдёт ссылка вида t.me/имя_канала, ссылка на сообщение или на тему, а для обычной группы — её chat id");
}
