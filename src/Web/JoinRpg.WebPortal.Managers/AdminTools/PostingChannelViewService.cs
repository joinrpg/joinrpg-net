using JoinRpg.Common.Telegram;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DomainTypes.Posting;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Interfaces.Posting;
using JoinRpg.Web.AdminTools.Advertisement;
using Microsoft.AspNetCore.Http;

namespace JoinRpg.WebPortal.Managers.AdminTools;

internal class PostingChannelViewService(
    ITelegramServiceFactory telegramServiceFactory,
    IOptions<TelegramLoginOptions> telegramLoginOptions,
    IPostingChannelRepository channelRepository,
    IUnitOfWork unitOfWork,
    IChannelControlServiceFactory channelControlServiceFactory,
    IHttpContextAccessor httpContextAccessor) : IPostingChannelClient
{
    /// <summary>Общая тема (General) форума супергруппы.</summary>
    private const int GeneralTopicId = 1;

    private CancellationToken RequestAborted => httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None;

    private string BotNameHint => telegramLoginOptions.Value.BotName is { Length: > 0 } botName ? " @" + botName : "";

    public async Task<ChannelAccessDto> CheckAccess(PostingChannelIdentification channelId)
    {
        var channel = await channelRepository.GetChannel(channelId);
        if (channel is null)
        {
            return new ChannelAccessDto(nameof(ChannelAccessStatus.Unknown), "Канал не найден");
        }
        var controlService = channelControlServiceFactory.Create(channel.Settings);
        if (controlService is null)
        {
            return new ChannelAccessDto(nameof(ChannelAccessStatus.Unknown), "Вид канала не поддерживается");
        }
        var access = await controlService.CheckAccess(RequestAborted);
        return new ChannelAccessDto(access.Status.ToString(), access.Reason);
    }

    public async Task<ResolvedTelegramTargetDto> ResolveLink(string link)
    {
        var parsed = TelegramLinkParser.Parse(link);
        var botInfo = telegramServiceFactory.GetBotInfo();
        var chat = await GetChat(parsed.ChatId is { } chatId
            ? botInfo.GetChatAsync(chatId, RequestAborted)
            : botInfo.GetChatAsync(parsed.Username!, RequestAborted));
        var target = new TelegramSendTarget(chat.ChatId, GetThread(parsed, chat));
        await EnsureCanCreate(botInfo, target, chat);
        return new ResolvedTelegramTargetDto(target, chat.Title);
    }

    public async Task CreateChannel(CreateChannelRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new PostingChannelActionRefusedException("Название канала не указано");
        }
        var botInfo = telegramServiceFactory.GetBotInfo();
        var chat = await GetChat(botInfo.GetChatAsync(request.Target.ChatId, RequestAborted));
        await EnsureCanCreate(botInfo, request.Target, chat);
        unitOfWork.GetPostingChannelWriteRepository().CreateChannel(
            request.Name.Trim(),
            new TelegramChannelSettings(request.Target.ChatId, request.Target.MessageThreadId));
        await unitOfWork.SaveChangesAsync();
    }

    /// <summary>
    /// Тема, в которую ведёт ссылка. Темы есть только у супергрупп с форумом; в остальных чатах число в ссылке —
    /// номер сообщения. Ссылка <c>t.me/c/чат/N</c> в форуме считается ссылкой на тему N (её даёт «Копировать
    /// ссылку на тему»), хотя так же выглядит ссылка на сообщение N в общей теме — Bot API их не различает.
    /// </summary>
    internal static TelegramMessageThreadId? GetThread(TelegramLink link, TelegramChatInfo chat)
    {
        if (chat is not { Kind: TelegramChatKind.Supergroup, IsForum: true })
        {
            return null;
        }
        // Публикация без темы и так уходит в общую тему
        return (link.Thread ?? link.First) is { } thread and not GeneralTopicId ? new TelegramMessageThreadId(thread) : null;
    }

    private async Task<TelegramChatInfo> GetChat(Task<TelegramChatInfoResult> request)
    {
        return await request switch
        {
            TelegramChatInfoSucceeded succeeded => succeeded.Chat,
            TelegramChatInfoNotFound => throw new PostingChannelActionRefusedException(
                $"Бот не видит этот чат — добавьте бота{BotNameHint} в канал или чат и попробуйте снова"),
            TelegramChatInfoDisabled => throw new PostingChannelActionRefusedException("Telegram-бот не настроен"),
            TelegramChatInfoFailed failed => throw new InvalidOperationException(
                $"Telegram getChat failed: {failed.Error.Description ?? failed.Error.Kind.ToString()}"),
        };
    }

    private async Task EnsureCanCreate(ITelegramBotInfoProvider botInfo, TelegramSendTarget target, TelegramChatInfo chat)
    {
        var access = await botInfo.CheckAccessAsync(chat.ChatId, RequestAborted) switch
        {
            TelegramChatAccessSucceeded succeeded => succeeded.Status,
            TelegramChatAccessDisabled => throw new PostingChannelActionRefusedException("Telegram-бот не настроен"),
            TelegramChatAccessFailed failed => throw new InvalidOperationException(
                $"Telegram access check failed: {failed.Error.Description ?? failed.Error.Kind.ToString()}"),
        };
        var existing = await channelRepository.GetAllChannels();
        EnsureCanCreate(target, chat, access, existing, BotNameHint);
    }

    internal static void EnsureCanCreate(
        TelegramSendTarget target,
        TelegramChatInfo chat,
        TelegramChatAccessStatus access,
        IReadOnlyCollection<PostingChannelInfo> existing,
        string botNameHint = "")
    {
        var isForum = chat is { Kind: TelegramChatKind.Supergroup, IsForum: true };
        if (target.MessageThreadId is { Value: <= 0 })
        {
            throw new PostingChannelActionRefusedException("Номер темы должен быть положительным");
        }
        // Общая тема форума — та же отправка без темы; отдельный номер дал бы второй канал на один адресат
        if (target.MessageThreadId is { Value: GeneralTopicId })
        {
            throw new PostingChannelActionRefusedException("Тема 1 — общая тема форума: чтобы публиковать в неё, дайте ссылку на сам чат");
        }
        if (target.MessageThreadId is not null && !isForum)
        {
            throw new PostingChannelActionRefusedException("В этом чате нет тем — дайте ссылку на сам чат");
        }
        switch (access)
        {
            case TelegramChatAccessStatus.NotMember:
                throw new PostingChannelActionRefusedException(
                    $"Бот не состоит в этом чате — добавьте бота{botNameHint} в канал или чат и попробуйте снова");
            case TelegramChatAccessStatus.NoPostingRights:
                throw new PostingChannelActionRefusedException(
                    "У бота нет прав публиковать в этом чате — в канале сделайте его администратором с правом публикации сообщений");
        }
        // Неактивные каналы тоже занимают адресат (чат + тема) — иначе один адресат можно было бы завести дважды
        var used = existing.Select(channel => channel.Settings).OfType<TelegramChannelSettings>();
        if (used.Any(settings => settings.Target == target))
        {
            throw new PostingChannelActionRefusedException(target.MessageThreadId switch
            {
                not null => "Эта тема чата уже занята каналом рекламы",
                null when isForum => "Этот чат уже занят каналом рекламы — чтобы публиковать в тему форума, дайте ссылку на тему",
                null => "Этот чат уже занят каналом рекламы",
            });
        }
    }
}
