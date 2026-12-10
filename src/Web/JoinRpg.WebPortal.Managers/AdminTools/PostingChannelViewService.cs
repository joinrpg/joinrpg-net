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
            new TelegramChannelSettings(request.ChatId));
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
        var usedChatIds = GetUsedChatIds(existing);
        return [.. botChats
            .Where(chat => !usedChatIds.Contains(chat.ChatId))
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
        if (GetUsedChatIds(existing).Contains(request.ChatId))
        {
            throw new PostingChannelActionRefusedException("Этот чат уже занят каналом рекламы");
        }
        if (botChats.All(chat => chat.ChatId != request.ChatId))
        {
            throw new PostingChannelActionRefusedException("Бот не состоит в этом чате или событие старше 24 часов — добавьте бота в чат и откройте диалог заново");
        }
    }

    // Неактивные каналы тоже занимают chat id — иначе один чат можно было бы завести дважды
    private static HashSet<TelegramChatId> GetUsedChatIds(IReadOnlyCollection<PostingChannelInfo> existing) =>
        [.. existing
            .Select(channel => channel.Settings)
            .OfType<TelegramChannelSettings>()
            .Select(settings => settings.ChatId)];
}
