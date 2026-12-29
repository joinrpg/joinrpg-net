using JoinRpg.Common.KogdaIgraClient;
using JoinRpg.Services.Interfaces.Integrations.KogdaIgra;
using JoinRpg.Web.ProjectCommon.KogdaIgra;

namespace JoinRpg.WebPortal.Managers.AdminTools;

public static class ViewModelBuilders
{
    public static SyncStatusViewModel ToViewModel(this SyncStatus status) => new(status.CountOfGames, status.LastUpdated, status.PendingGamesCount);

    public static KogdaIgraCardViewModel ToViewModel(this KogdaIgraGameData game, KogdaIgraOptions options)
    {
        return new KogdaIgraCardViewModel(
            game.Id,
            KogdaIgraUri: options.GetGameUri(game.Id),
            Name: game.Name,
            Begin: game.Begin,
            End: game.End,
            RegionName: game.RegionName,
            MasterGroupName: game.MasterGroupName,
            SiteUri: game.SiteUri,
            Vk: game.VkClub,
            LiveJournal: game.LjComm,
            TelegramChannel: game.TelegramChannel,
            Status: game.Status
            );
    }

    public static KogdaIgraShortViewModel ToViewModel(this KogdaIgraGameLink game, KogdaIgraOptions options)
        => new(game.Id, game.Name, options.GetGameUri(game.Id), Year: null);

    private static Uri GetGameUri(this KogdaIgraOptions options, KogdaIgraIdentification id)
        => new(options.HostName, $"/game/{id.Value}/");
}
