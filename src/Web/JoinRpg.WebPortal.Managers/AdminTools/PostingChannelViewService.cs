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
    private CancellationToken RequestAborted => httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None;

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

    public async Task<AvailableChatsResponse> GetAvailableChats()
    {
        var botChats = await GetBotChats();
        if (botChats is null)
        {
            return new AvailableChatsResponse(Enabled: false, BotName: null, []);
        }
        var existing = await channelRepository.GetAllChannels();
        return new AvailableChatsResponse(Enabled: true, telegramLoginOptions.Value.BotName, FilterAvailable(botChats, existing));
    }

    public async Task CreateChannel(CreateChannelRequest request)
    {
        var botChats = await GetBotChats();
        var existing = await channelRepository.GetAllChannels();
        EnsureCanCreate(request, botChats, existing);
        unitOfWork.GetPostingChannelWriteRepository().CreateChannel(
            request.Name.Trim(),
            new TelegramChannelSettings(request.ChatId, request.MessageThreadId));
        await unitOfWork.SaveChangesAsync();
    }

    /// <returns>Недавние чаты бота; <see langword="null"/>, если бот выключен.</returns>
    private async Task<IReadOnlyCollection<TelegramBotChat>?> GetBotChats()
    {
        var result = await telegramServiceFactory.GetBotInfo().GetRecentChatsAsync(RequestAborted);
        return result switch
        {
            TelegramRecentChatsSucceeded succeeded => succeeded.Chats,
            TelegramRecentChatsDisabled => null,
            TelegramRecentChatsFailed failed => throw new InvalidOperationException(
                $"Telegram chat discovery failed: {failed.Error.Description ?? failed.Error.Kind.ToString()}"),
        };
    }

    internal static IReadOnlyCollection<AvailableChatDto> FilterAvailable(
        IReadOnlyCollection<TelegramBotChat> botChats, IReadOnlyCollection<PostingChannelInfo> existing)
    {
        // Адресат — пара (чат, тема), каналы без темы и с темами в одной супергруппе уживаются. Поэтому чат
        // без тем, уже занятый каналом, скрываем, а супергруппу оставляем — в ней можно завести ещё тему.
        // Та же уникальность пары проверяется в EnsureCanCreate.
        var wholeChatIds = GetUsedTargets(existing)
            .Where(target => target.MessageThreadId is null)
            .Select(target => target.ChatId)
            .ToHashSet();
        return [.. botChats
            .Where(chat => chat.Kind == TelegramChatKind.Supergroup || !wholeChatIds.Contains(chat.ChatId))
            .Select(chat => new AvailableChatDto(chat.ChatId, chat.Title))];
    }

    /// <param name="botChats">Недавние чаты бота; <see langword="null"/>, если бот выключен.</param>
    internal static void EnsureCanCreate(
        CreateChannelRequest request, IReadOnlyCollection<TelegramBotChat>? botChats, IReadOnlyCollection<PostingChannelInfo> existing)
    {
        if (botChats is null)
        {
            throw new PostingChannelActionRefusedException("Telegram-бот не настроен");
        }
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new PostingChannelActionRefusedException("Название канала не указано");
        }
        if (request.MessageThreadId is { Value: <= 0 })
        {
            throw new PostingChannelActionRefusedException("Номер темы должен быть положительным");
        }
        // Общая тема форума — та же отправка без темы; отдельный номер дал бы второй канал на один адресат
        if (request.MessageThreadId is { Value: GeneralTopicId })
        {
            throw new PostingChannelActionRefusedException("Номер 1 — общая тема форума: чтобы публиковать в неё, оставьте номер темы пустым");
        }
        if (botChats.FirstOrDefault(chat => chat.ChatId == request.ChatId) is not { } botChat)
        {
            throw new PostingChannelActionRefusedException("Бот не состоит в этом чате или событие старше 24 часов — добавьте бота в чат и откройте диалог заново");
        }
        // Темы (форумы) бывают только у супергрупп. Включён ли в супергруппе форум, discovery не знает —
        // тему в супергруппе без форума Telegram отклонит при отправке
        if (request.MessageThreadId is not null && botChat.Kind != TelegramChatKind.Supergroup)
        {
            throw new PostingChannelActionRefusedException("Темы бывают только в супергруппах — уберите номер темы или выберите супергруппу");
        }
        if (GetUsedTargets(existing).Contains(new TelegramChannelSettings(request.ChatId, request.MessageThreadId)))
        {
            throw new PostingChannelActionRefusedException(request.MessageThreadId switch
            {
                not null => "Эта тема чата уже занята каналом рекламы",
                null when botChat.Kind == TelegramChatKind.Supergroup
                    => "Этот чат уже занят каналом рекламы — чтобы публиковать в тему форума, укажите номер темы",
                null => "Этот чат уже занят каналом рекламы",
            });
        }
    }

    /// <summary>Общая тема (General) форума супергруппы.</summary>
    private const int GeneralTopicId = 1;

    // Неактивные каналы тоже занимают адресат (чат + тема) — иначе один адресат можно было бы завести дважды
    private static HashSet<TelegramChannelSettings> GetUsedTargets(IReadOnlyCollection<PostingChannelInfo> existing) =>
        [.. existing
            .Select(channel => channel.Settings)
            .OfType<TelegramChannelSettings>()];
}
