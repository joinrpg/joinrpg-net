using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests;
using Telegram.Bot.Requests.Abstractions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace JoinRpg.Common.Telegram;

internal sealed class TelegramBotInfoProvider(
    IOptions<TelegramBotOptions> options,
    IHttpClientFactory httpClientFactory) : ITelegramBotInfoProvider
{
    private readonly TelegramBotClient? client = TelegramHttpClientFactory.CreateBotClient(options.Value, httpClientFactory);

    public async Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
    {
        if (client is null)
        {
            return new TelegramBotInfoDisabled();
        }

        return await TelegramErrorMapper.ExecuteAsync<TelegramBotInfoResult>(
            async () =>
            {
                var user = await client.GetMe(cancellationToken);
                var username = user.Username
                    ?? throw new InvalidOperationException("Telegram getMe response did not contain bot username.");
                return new TelegramBotInfoSucceeded(new TelegramBotInfo(new TelegramChatId(user.Id), username));
            },
            error => new TelegramBotInfoFailed(error),
            cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
    {
        if (client is null)
        {
            return new TelegramRecentChatsDisabled();
        }

        return await TelegramErrorMapper.ExecuteAsync<TelegramRecentChatsResult>(
            async () =>
            {
                var updates = await client.GetUpdates(
                    allowedUpdates: [UpdateType.MyChatMember],
                    cancellationToken: cancellationToken);
                return new TelegramRecentChatsSucceeded(GetLatestJoinedChats(updates));
            },
            error => new TelegramRecentChatsFailed(error),
            cancellationToken);
    }

    public async Task<TelegramChatAccessResult> CheckAccessAsync(
        TelegramChatId chatId,
        CancellationToken cancellationToken = default)
    {
        if (client is null)
        {
            return new TelegramChatAccessDisabled();
        }

        return await TelegramErrorMapper.ExecuteAsync<TelegramChatAccessResult>(
            async () =>
            {
                try
                {
                    var chat = await client.SendRequest<ChatAccessInfo>(new GetChatForAccessRequest(new ChatId(chatId.Value)), cancellationToken);
                    var member = await client.GetChatMember(new ChatId(chatId.Value), client.BotId, cancellationToken);
                    return MapAccess(chat, member);
                }
                catch (ApiRequestException exception) when (TelegramErrorMapper.IsMembershipError(exception))
                {
                    return new TelegramChatAccessSucceeded(TelegramChatAccessStatus.NotMember);
                }
            },
            error => new TelegramChatAccessFailed(error),
            cancellationToken);
    }

    /// <inheritdoc/>
    public Task<TelegramChatInfoResult> GetChatAsync(TelegramChatId chatId, CancellationToken cancellationToken = default)
        => GetChatInfoAsync(new ChatId(chatId.Value), cancellationToken);

    /// <inheritdoc/>
    public Task<TelegramChatInfoResult> GetChatAsync(string username, CancellationToken cancellationToken = default)
    {
        if (client is null)
        {
            return Task.FromResult<TelegramChatInfoResult>(new TelegramChatInfoDisabled());
        }
        var name = username?.Trim().TrimStart('@') ?? "";
        // Username в Telegram — латиница, цифры и подчёркивание; иное Telegram.Bot отклонил бы исключением
        if (name.Length == 0 || !name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
        {
            return Task.FromResult<TelegramChatInfoResult>(new TelegramChatInfoNotFound());
        }
        return GetChatInfoAsync(new ChatId("@" + name), cancellationToken);
    }

    private async Task<TelegramChatInfoResult> GetChatInfoAsync(ChatId chatId, CancellationToken cancellationToken)
    {
        if (client is null)
        {
            return new TelegramChatInfoDisabled();
        }

        return await TelegramErrorMapper.ExecuteAsync<TelegramChatInfoResult>(
            async () =>
            {
                try
                {
                    // Свой урезанный ответ вместо ChatFullInfo: тот требует полей, которые Telegram может перестать отдавать
                    var chat = await client.SendRequest<ChatSummaryInfo>(new GetChatSummaryRequest(chatId), cancellationToken);
                    return GetKind(chat.Type) is { } kind
                        ? new TelegramChatInfoSucceeded(new TelegramChatInfo(
                            new TelegramChatId(chat.Id),
                            chat.Title ?? chat.Username ?? chat.Id.ToString(),
                            kind,
                            chat.IsForum ?? false))
                        : new TelegramChatInfoNotFound();
                }
                catch (ApiRequestException exception) when (TelegramErrorMapper.IsMembershipError(exception))
                {
                    return new TelegramChatInfoNotFound();
                }
            },
            error => new TelegramChatInfoFailed(error),
            cancellationToken);
    }

    private static List<TelegramBotChat> GetLatestJoinedChats(Update[] updates)
    {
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

        return latestByChat.Values
            .Where(item => item.Status is ChatMemberStatus.Member or ChatMemberStatus.Administrator)
            .Select(item => item.Chat)
            .ToList();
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

    private sealed class GetChatSummaryRequest : GetChatRequest, IRequest<ChatSummaryInfo>
    {
        [SetsRequiredMembers]
        public GetChatSummaryRequest(ChatId chatId) => ChatId = chatId;
    }

    private sealed class ChatSummaryInfo
    {
        [JsonPropertyName("id")]
        public required long Id { get; init; }

        [JsonPropertyName("type")]
        public required ChatType Type { get; init; }

        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("username")]
        public string? Username { get; init; }

        [JsonPropertyName("is_forum")]
        public bool? IsForum { get; init; }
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
