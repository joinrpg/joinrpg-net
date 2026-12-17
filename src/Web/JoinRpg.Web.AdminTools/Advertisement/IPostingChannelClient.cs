using JoinRpg.DomainTypes.Posting;

namespace JoinRpg.Web.AdminTools.Advertisement;

public interface IPostingChannelClient
{
    Task<AvailableChatsResponse> GetAvailableChats();
    Task CreateChannel(CreateChannelRequest request);
    Task<ChannelAccessDto> CheckAccess(PostingChannelIdentification channelId);
}

public record ChannelAccessDto(string Status, string? Reason);

public record AvailableChatsResponse(bool Enabled, string? BotName, IReadOnlyCollection<AvailableChatDto> Chats);

public record AvailableChatDto(TelegramChatId ChatId, string Title);

/// <param name="MessageThreadId">Тема форума в супергруппе; null — публиковать в чат без темы.</param>
public record CreateChannelRequest(TelegramChatId ChatId, string Name, TelegramMessageThreadId? MessageThreadId = null);
