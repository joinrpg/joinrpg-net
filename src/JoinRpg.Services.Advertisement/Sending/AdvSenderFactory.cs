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
        if (TryGetTelegramTarget(channel) is not { } target)
        {
            return null;
        }

        return new TelegramSingleHotRoleSender(target, telegramServiceFactory.GetSender(), htmlPreparer, kogdaIgraOptions.Value);
    }

    public INewlyOpenedProjectsDigestSender? CreateNewlyOpenedProjectsDigestSender(PostingChannelInfo channel)
    {
        if (TryGetTelegramTarget(channel) is not { } target)
        {
            return null;
        }

        return new TelegramNewlyOpenedProjectsDigestSender(target, telegramServiceFactory.GetSender(), htmlPreparer, projectUriLocator);
    }

    private static TelegramSendTarget? TryGetTelegramTarget(PostingChannelInfo channel) =>
        channel.Settings switch
        {
            TelegramChannelSettings { ChatId.Id: 0 } => null,
            TelegramChannelSettings telegramSettings => telegramSettings.Target,
        };
}
