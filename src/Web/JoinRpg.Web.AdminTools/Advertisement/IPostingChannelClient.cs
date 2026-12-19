using JoinRpg.DomainTypes.Posting;

namespace JoinRpg.Web.AdminTools.Advertisement;

public interface IPostingChannelClient
{
    /// <summary>
    /// Находит адресат по ссылке на канал, чат, сообщение или тему Telegram и проверяет, что в него можно завести канал.
    /// </summary>
    /// <exception cref="PostingChannelActionRefusedException">Ссылка не разобрана, бот не видит чат или адресат занят.</exception>
    Task<ResolvedTelegramTargetDto> ResolveLink(string link);
    Task CreateChannel(CreateChannelRequest request);
    Task<ChannelAccessDto> CheckAccess(PostingChannelIdentification channelId);
}

public record ChannelAccessDto(string Status, string? Reason);

/// <param name="Target">Чат и тема форума, если ссылка вела на тему.</param>
/// <param name="Title">Название чата в Telegram.</param>
public record ResolvedTelegramTargetDto(TelegramSendTarget Target, string Title);

public record CreateChannelRequest(TelegramSendTarget Target, string Name);
