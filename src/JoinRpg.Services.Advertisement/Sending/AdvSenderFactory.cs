using JoinRpg.Common.Telegram;
using Microsoft.Extensions.Options;

namespace JoinRpg.Services.Advertisement.Sending;

internal class AdvSenderFactory(
    ITelegramServiceFactory telegramServiceFactory,
    ITelegramHtmlPreparer htmlPreparer,
    IOptions<KogdaIgraOptions> kogdaIgraOptions,
    IUriLocator<ProjectIdentification> projectUriLocator) : IAdvSenderFactory
{
    public ISingleHotRoleSender? Create(PostingChannelInfo channel)
    {
        if (TryGetTelegramChatId(channel) is not { } chatId)
        {
            return null;
        }

        return new TelegramSingleHotRoleSender(chatId, telegramServiceFactory.GetSender(), htmlPreparer, kogdaIgraOptions.Value);
    }

    public INewlyOpenedProjectsDigestSender? CreateNewlyOpenedProjectsDigestSender(PostingChannelInfo channel)
    {
        if (TryGetTelegramChatId(channel) is not { } chatId)
        {
            return null;
        }

        return new TelegramNewlyOpenedProjectsDigestSender(chatId, telegramServiceFactory.GetSender(), htmlPreparer, projectUriLocator);
    }

    private static TelegramChatId? TryGetTelegramChatId(PostingChannelInfo channel) =>
        channel.Settings switch
        {
            TelegramChannelSettings { ChatId.Id: 0 } => null,
            TelegramChannelSettings telegramSettings => telegramSettings.ChatId,
        };
}
