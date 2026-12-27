namespace JoinRpg.Common.KogdaIgraClient;

internal class KogdaIgraApiClient(HttpClient httpClient) : IKogdaIgraApiClient
{
    public async Task<KogdaIgraGameUpdateMarker[]> GetChangedGamesSince(DateTimeOffset since)
    {
        var sinceAsUnixTimestamp = ConvertToKogdaIgraTimeStamp(since);

        HttpResponseMessage result;
        try
        {
            result = (await httpClient.GetAsync($"api/changed/{sinceAsUnixTimestamp}")).EnsureSuccessStatusCode();
        }
        catch (Exception e)
        {
            throw new KogdaIgraConnectException(e);
        }
        var strResult = await result.Content.ReadAsStringAsync();

        return ResultParser.ParseGameUpdateMarkers(strResult);
    }

    //For tests
    // API ждёт обычный Unix timestamp: он не зависит от часового пояса, сдвигать его на московское время нельзя.
    internal static long ConvertToKogdaIgraTimeStamp(DateTimeOffset since) => Math.Max(since.ToUnixTimeSeconds(), 0);

    public async Task<KogdaIgraGameInfo?> GetGameInfo(int gameId)
    {
        HttpResponseMessage result;
        try
        {
            result = (await httpClient.GetAsync($"api/game/{gameId}")).EnsureSuccessStatusCode();
        }
        catch (Exception e)
        {
            throw new KogdaIgraConnectException(e);
        }
        var strResult = await result.Content.ReadAsStringAsync();
        var ret = ResultParser.TryParseGameInfo(strResult, gameId);
        if (ret is null || ret.Id == 0)
        {
            return null;
        }
        if (ret.Id != gameId && string.IsNullOrWhiteSpace(ret.Name))
        {
            throw new KogdaIgraParseException(gameId, "Incorrect record");
        }
        return ret;
    }
}
