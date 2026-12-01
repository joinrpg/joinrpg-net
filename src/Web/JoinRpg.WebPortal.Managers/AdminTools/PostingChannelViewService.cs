using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DomainTypes.Posting;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Interfaces.Posting;
using JoinRpg.Web.AdminTools.Advertisement;
using Microsoft.AspNetCore.Http;

namespace JoinRpg.WebPortal.Managers.AdminTools;

#pragma warning disable CS0618 // Временный chat-адаптер нужен для BotName до следующей итерации
internal class PostingChannelViewService(
    ITelegramBotChatsService telegramBotChatsService,
    IPostingChannelRepository channelRepository,
    IUnitOfWork unitOfWork,
    IChannelControlServiceFactory channelControlServiceFactory,
    IHttpContextAccessor httpContextAccessor) : IPostingChannelClient
#pragma warning restore CS0618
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
        var botChats = await telegramBotChatsService.GetBotChats(RequestAborted);
        var existing = await channelRepository.GetAllChannels();
        return new AvailableChatsResponse(botChats.Enabled, botChats.BotName, FilterAvailable(botChats, existing));
    }

    public async Task CreateChannel(CreateChannelRequest request)
    {
        var botChats = await telegramBotChatsService.GetBotChats(RequestAborted);
        var existing = await channelRepository.GetAllChannels();
        EnsureCanCreate(request, botChats, existing);
        unitOfWork.GetPostingChannelWriteRepository().CreateChannel(
            request.Name.Trim(),
            new TelegramChannelSettings(request.ChatId));
        await unitOfWork.SaveChangesAsync();
    }

    internal static IReadOnlyCollection<AvailableChatDto> FilterAvailable(
        TelegramBotChatsResult botChats, IReadOnlyCollection<PostingChannelInfo> existing)
    {
        var usedChatIds = GetUsedChatIds(existing);
        return [.. botChats.Chats
            .Where(chat => !usedChatIds.Contains(chat.ChatId))
            .Select(chat => new AvailableChatDto(chat.ChatId, chat.Title))];
    }

    internal static void EnsureCanCreate(
        CreateChannelRequest request, TelegramBotChatsResult botChats, IReadOnlyCollection<PostingChannelInfo> existing)
    {
        if (!botChats.Enabled)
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
        if (botChats.Chats.All(chat => chat.ChatId != request.ChatId))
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
