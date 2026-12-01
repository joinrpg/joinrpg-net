using System.Globalization;
using System.Net;
using JoinRpg.Common.Telegram;

namespace JoinRpg.Services.Advertisement.Sending;

internal class TelegramNewlyOpenedProjectsDigestSender(
    TelegramChatId chatId,
    ITelegramServiceFactory telegramServiceFactory,
    ITelegramHtmlPreparer htmlPreparer,
    IUriLocator<ProjectIdentification> projectUriLocator) : INewlyOpenedProjectsDigestSender
{
    public async Task<SendingResult> Send(IReadOnlyList<(ProjectAdvertisementCandidate Project, KogdaIgraGameData Game)> entries)
    {
        var message = BuildMessage(entries, p => projectUriLocator.GetUri(p.ProjectId));
        var prepared = htmlPreparer.Prepare(message.Contents);
        var result = await telegramServiceFactory.GetSender().SendAsync(
            new TelegramOutgoingMessage(chatId, prepared.Contents, TelegramTextFormat.Html));
        return TelegramSendResultMapper.ToSendingResult(result);
    }

    // TODO[Localize]
    internal static TelegramHtmlString BuildMessage(
        IReadOnlyList<(ProjectAdvertisementCandidate Project, KogdaIgraGameData Game)> entries,
        Func<ProjectAdvertisementCandidate, Uri> getProjectUri)
    {
        var lines = entries.Select(e => BuildLine(e.Project, e.Game, getProjectUri(e.Project)));

        var text =
            "<strong>На прошлой неделе открылись заявки:</strong>\n\n" +
            string.Join("\n", lines) + "\n\n" +
            "<em>Бот JoinRpg (<a href=\"https://docs.joinrpg.ru/call_to_larp/\">что это/как попасть</a>?)</em>";

        return new TelegramHtmlString(text);
    }

    private static readonly char[] QuoteChars = ['«', '»', '"', '\'', '„', '“', '”', '‚', '‘', '’'];

    private static string BuildLine(ProjectAdvertisementCandidate project, KogdaIgraGameData game, Uri projectUri)
    {
        // Как и в TelegramSingleHotRoleSender, только <strong>/<em>/<a> переживают санитайзер Telegram.
        var masterGroupSuffix = string.IsNullOrWhiteSpace(game.MasterGroupName)
            ? string.Empty
            : BuildMasterGroupSuffix(game.MasterGroupName);

        var dateRangeString = DateRangeFormatter.FormatDisplay(
            new DateRange(game.Begin, game.End), CultureInfo.GetCultureInfo("ru-RU"));

        return $"«<a href=\"{projectUri}\">{WebUtility.HtmlEncode(project.ProjectName.Value)}</a>», " +
            $"{WebUtility.HtmlEncode(game.RegionName)}{masterGroupSuffix}, {dateRangeString} ";
    }

    private static string BuildMasterGroupSuffix(string masterGroupName)
    {
        var encoded = WebUtility.HtmlEncode(masterGroupName);

        // Если название уже содержит кавычки — не оборачиваем его ещё раз.
        return masterGroupName.IndexOfAny(QuoteChars) >= 0
            ? $" ({encoded})"
            : $" («{encoded}»)";
    }
}
