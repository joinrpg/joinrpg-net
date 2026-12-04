using JoinRpg.Common.Telegram;
using JoinRpg.Services.Interfaces.Posting;

namespace JoinRpg.Services.Impl.Telegram;

/// <summary>
/// Контроль доступа бота к Telegram-каналу публикации поверх общего сервиса сведений о боте.
/// </summary>
public class TelegramChannelControlService(TelegramChatId chatId, ITelegramBotInfoProvider telegramBotInfoProvider) : IChannelControlService
{
    public async Task<ChannelAccess> CheckAccess(CancellationToken cancellationToken)
    {
        var result = await telegramBotInfoProvider.CheckAccessAsync(chatId, cancellationToken);
        return result switch
        {
            TelegramChatAccessSucceeded succeeded => MapStatus(succeeded.Status),
            // TODO[Localize]
            TelegramChatAccessDisabled => ChannelAccess.Unknown("Telegram-бот не настроен"),
            TelegramChatAccessFailed failed => ChannelAccess.Unknown(
                failed.Error.Description ?? failed.Error.Kind.ToString()),
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
    }

    private static ChannelAccess MapStatus(TelegramChatAccessStatus status) => status switch
    {
        TelegramChatAccessStatus.Allowed => ChannelAccess.HasAccess,
        TelegramChatAccessStatus.NotMember => new ChannelAccess(ChannelAccessStatus.NotMember, null),
        TelegramChatAccessStatus.NoPostingRights => new ChannelAccess(ChannelAccessStatus.NoPostingRights, null),
        // TODO[Localize]
        TelegramChatAccessStatus.Unknown => ChannelAccess.Unknown("Telegram вернул неизвестный статус доступа"),
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown Telegram chat access status."),
    };
}
