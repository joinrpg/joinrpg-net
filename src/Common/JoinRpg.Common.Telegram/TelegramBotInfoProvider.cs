using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests;
using Telegram.Bot.Requests.Abstractions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace JoinRpg.Common.Telegram;

internal sealed class TelegramBotInfoProvider : ITelegramBotInfoProvider
{
    private readonly TelegramBotClient? client;
    private readonly long botId;

    public TelegramBotInfoProvider(
        IOptions<TelegramBotOptions> options,
        IHttpClientFactory httpClientFactory)
    {
        if (!options.Value.IsEnabled)
        {
            return;
        }

        botId = options.Value.BotId?.Value
            ?? throw new InvalidOperationException("Telegram BotId must be configured when the bot is enabled.");
        var httpClient = httpClientFactory.CreateClient(TelegramHttpClientFactory.HttpClientName);
        var clientOptions = new TelegramBotClientOptions($"{botId}:{options.Value.BotSecret}")
        {
            RetryCount = 0,
        };
        client = new TelegramBotClient(clientOptions, httpClient);
    }

    public async Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
    {
        if (client is null)
        {
            return new TelegramBotInfoDisabled();
        }

        try
        {
            var user = await client.GetMe(cancellationToken);
            var username = user.Username
                ?? throw new InvalidOperationException("Telegram getMe response did not contain bot username.");
            return new TelegramBotInfoSucceeded(new TelegramBotInfo(new TelegramChatId(user.Id), username));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            return new TelegramBotInfoFailed(TelegramErrorMapper.FromTransportException(exception));
        }
        catch (ApiRequestException exception)
        {
            return new TelegramBotInfoFailed(TelegramErrorMapper.FromApiException(exception));
        }
        catch (RequestException exception) when (
            exception.InnerException is OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
        catch (RequestException exception) when (
            exception.InnerException is OperationCanceledException or HttpRequestException or TimeoutException)
        {
            return new TelegramBotInfoFailed(TelegramErrorMapper.FromTransportException(exception.InnerException));
        }
        catch (RequestException exception) when (exception.HttpStatusCode is null && exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
        catch (RequestException exception)
        {
            return new TelegramBotInfoFailed(TelegramErrorMapper.FromRequestException(exception));
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            return new TelegramBotInfoFailed(TelegramErrorMapper.FromTransportException(exception));
        }
    }

    /// <inheritdoc/>
    public async Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
    {
        if (client is null)
        {
            return new TelegramRecentChatsDisabled();
        }

        try
        {
            var updates = await client.GetUpdates(
                allowedUpdates: [UpdateType.MyChatMember],
                cancellationToken: cancellationToken);
            var latestByChat = new Dictionary<long, (TelegramBotChat Chat, ChatMemberStatus Status)>();
            foreach (var update in updates)
            {
                if (update.MyChatMember is not { } memberUpdate
                    || GetKind(memberUpdate.Chat.Type) is not { } kind)
                {
                    continue;
                }

                var chat = memberUpdate.Chat;
                latestByChat[chat.Id] = (
                    new TelegramBotChat(new TelegramChatId(chat.Id), GetTitle(chat), kind),
                    memberUpdate.NewChatMember.Status);
            }

            var chats = latestByChat.Values
                .Where(item => item.Status is ChatMemberStatus.Member or ChatMemberStatus.Administrator)
                .Select(item => item.Chat)
                .ToList();
            return new TelegramRecentChatsSucceeded(chats);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            return new TelegramRecentChatsFailed(TelegramErrorMapper.FromTransportException(exception));
        }
        catch (ApiRequestException exception)
        {
            return new TelegramRecentChatsFailed(TelegramErrorMapper.FromApiException(exception));
        }
        catch (RequestException exception) when (
            exception.InnerException is OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
        catch (RequestException exception) when (
            exception.InnerException is OperationCanceledException or HttpRequestException or TimeoutException)
        {
            return new TelegramRecentChatsFailed(TelegramErrorMapper.FromTransportException(exception.InnerException));
        }
        catch (RequestException exception) when (exception.HttpStatusCode is null && exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
        catch (RequestException exception)
        {
            return new TelegramRecentChatsFailed(TelegramErrorMapper.FromRequestException(exception));
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            return new TelegramRecentChatsFailed(TelegramErrorMapper.FromTransportException(exception));
        }
    }

    public async Task<TelegramChatAccessResult> CheckAccessAsync(
        TelegramChatId chatId,
        CancellationToken cancellationToken = default)
    {
        if (client is null)
        {
            return new TelegramChatAccessDisabled();
        }

        try
        {
            var chat = await client.SendRequest<ChatAccessInfo>(new GetChatForAccessRequest(new ChatId(chatId.Value)), cancellationToken);
            var member = await client.GetChatMember(new ChatId(chatId.Value), botId, cancellationToken);
            return MapAccess(chat, member);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            return new TelegramChatAccessFailed(TelegramErrorMapper.FromTransportException(exception));
        }
        catch (ApiRequestException exception) when (TelegramErrorMapper.IsMembershipError(exception))
        {
            return new TelegramChatAccessSucceeded(TelegramChatAccessStatus.NotMember);
        }
        catch (ApiRequestException exception)
        {
            return new TelegramChatAccessFailed(TelegramErrorMapper.FromApiException(exception));
        }
        catch (RequestException exception) when (
            exception.InnerException is OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
        catch (RequestException exception) when (
            exception.InnerException is OperationCanceledException or HttpRequestException or TimeoutException)
        {
            return new TelegramChatAccessFailed(TelegramErrorMapper.FromTransportException(exception.InnerException));
        }
        catch (RequestException exception) when (exception.HttpStatusCode is null && exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
        catch (RequestException exception)
        {
            return new TelegramChatAccessFailed(TelegramErrorMapper.FromRequestException(exception));
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException)
        {
            return new TelegramChatAccessFailed(TelegramErrorMapper.FromTransportException(exception));
        }
    }

    private static TelegramChatKind? GetKind(ChatType chatType) => chatType switch
    {
        ChatType.Channel => TelegramChatKind.Channel,
        ChatType.Group => TelegramChatKind.Group,
        ChatType.Supergroup => TelegramChatKind.Supergroup,
        _ => null,
    };

    private static string GetTitle(Chat chat) => chat.Title ?? chat.Username ?? chat.Id.ToString();

    private static TelegramChatAccessSucceeded MapAccess(ChatAccessInfo chat, ChatMember member)
    {
        if (member is ChatMemberLeft or ChatMemberBanned or ChatMemberRestricted { IsMember: false })
        {
            return new TelegramChatAccessSucceeded(TelegramChatAccessStatus.NotMember);
        }

        return chat.Type switch
        {
            ChatType.Channel => member switch
            {
                ChatMemberAdministrator administrator
                    => new TelegramChatAccessSucceeded(PostingRights(administrator.CanPostMessages)),
                _ when member.Status == ChatMemberStatus.Creator
                    => new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Allowed),
                _ when member.Status is ChatMemberStatus.Member or ChatMemberStatus.Restricted
                    => new TelegramChatAccessSucceeded(TelegramChatAccessStatus.NoPostingRights),
                _ => new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Unknown),
            },
            ChatType.Group or ChatType.Supergroup => member switch
            {
                ChatMemberRestricted restricted
                    => new TelegramChatAccessSucceeded(PostingRights(restricted.CanSendMessages)),
                ChatMemberAdministrator
                    => new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Allowed),
                _ when member.Status == ChatMemberStatus.Creator
                    => new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Allowed),
                _ when member.Status == ChatMemberStatus.Member
                    => new TelegramChatAccessSucceeded(PostingRights(chat.Permissions?.CanSendMessages)),
                _ => new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Unknown),
            },
            _ => new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Unknown),
        };
    }

    private sealed class GetChatForAccessRequest : GetChatRequest, IRequest<ChatAccessInfo>
    {
        [SetsRequiredMembers]
        public GetChatForAccessRequest(ChatId chatId) => ChatId = chatId;
    }

    private sealed class ChatAccessInfo
    {
        [JsonPropertyName("type")]
        public required ChatType Type { get; init; }

        [JsonPropertyName("permissions")]
        public ChatPermissionsInfo? Permissions { get; init; }
    }

    private sealed class ChatPermissionsInfo
    {
        [JsonPropertyName("can_send_messages")]
        public bool? CanSendMessages { get; init; }
    }

    private static TelegramChatAccessStatus PostingRights(bool? canPost) => canPost switch
    {
        true => TelegramChatAccessStatus.Allowed,
        false => TelegramChatAccessStatus.NoPostingRights,
        null => TelegramChatAccessStatus.Unknown,
    };
}
