using System.Globalization;
using System.Net;
using JoinRpg.Markdown;

namespace JoinRpg.Services.Advertisement.Sending;

internal class TelegramSingleHotRoleSender(
    TelegramChatId chatId,
    ITelegramNotificationService telegramNotificationService,
    KogdaIgraOptions kogdaIgraOptions) : ISingleHotRoleSender
{
    public Task<SendingResult> Send(ProjectInfo project, DomainTypes.ProjectMetadata.ProjectDetails details, Character character, Uri addClaimUri)
    {
        var nearestFutureCard = details.NearestFutureOkKogdaIgraCard
            ?? throw new InvalidOperationException($"У проекта {project.ProjectId} нет карточки КогдаИгры в будущем со статусом Ок");

        var kogdaIgraCardUri = new Uri(kogdaIgraOptions.HostName, $"/game/{nearestFutureCard.Id.Value}/");

        var message = BuildMessage(
            character.CharacterName,
            project.ProjectName,
            character.Description,
            nearestFutureCard,
            kogdaIgraCardUri,
            addClaimUri);

        return telegramNotificationService.SendTelegramNotification(chatId, message);
    }

    // TODO[Localize]
    internal static TelegramHtmlString BuildMessage(
        string characterName,
        string projectName,
        MarkdownString? characterDescription,
        KogdaIgraGameData kogdaIgraGame,
        Uri kogdaIgraCardUri,
        Uri addClaimUri)
    {
        // Только <strong>/<em>/<a> переживают санитайзер Telegram (см. InitTelegramSanitizer в JoinRpg.Common.WebInfrastructure) —
        // заголовки (<h1>-<h6>) и <small> им не поддерживаются и вырезаются целиком вместе с содержимым,
        // поэтому вместо них используем <strong>/<em> и обычные переносы строк.
        var masterGroupSuffix = string.IsNullOrWhiteSpace(kogdaIgraGame.MasterGroupName)
            ? string.Empty
            : $" ({WebUtility.HtmlEncode(kogdaIgraGame.MasterGroupName)})";

        var dateRange = new DateRange(kogdaIgraGame.Begin, kogdaIgraGame.End);
        var dateRangeString = DateRangeFormatter.FormatDisplay(dateRange, CultureInfo.GetCultureInfo("ru-RU"));

        var vkLine = kogdaIgraGame.VkClub is { } vk
            ? $"ВК: <a href=\"https://vk.com/{vk.Value}\">{WebUtility.HtmlEncode(vk.Value)}</a>\n"
            : string.Empty;

        var text =
            $"<strong>Свободная роль «{WebUtility.HtmlEncode(characterName)}» на игре «{WebUtility.HtmlEncode(projectName)}»</strong>\n\n" +
            $"{WebUtility.HtmlEncode(kogdaIgraGame.Name)}, {WebUtility.HtmlEncode(kogdaIgraGame.RegionName)}{masterGroupSuffix}\n" +
            $"{dateRangeString}\n" +
            $"{kogdaIgraCardUri}\n" +
            vkLine +
            "\n" +
            $"<strong>{WebUtility.HtmlEncode(characterName)}</strong>\n\n" +
            $"{characterDescription.ToHtmlString().Value}\n\n" +
            $"<a href=\"{addClaimUri}\">Подать заявку</a>\n\n" +
            "<em>Бот JoinRpg (<a href=\"https://docs.joinrpg.ru/call_to_larp/\">что это/как попасть</a>?)</em>";
        return new TelegramHtmlString(text);
    }
}
