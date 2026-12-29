using System.Net.Http.Headers;
using JoinRpg.XGameApi.Contract;
using JoinRpg.XGameApi.Contract.Schedule;

namespace JoinRpg.IntegrationTest.TestInfrastructure;

/// <summary>
/// Typed HTTP client for XApi and XGameApi endpoints.
/// All methods throw HttpRequestException on non-success status codes.
/// </summary>
public class XApiClient(HttpClient httpClient)
{
    /// <summary>POST /x-api/token — get JWT token</summary>
    public async Task<AuthenticationResponse> LoginAsync(string username, string password)
    {
        var response = await httpClient.PostAsync("/x-api/token",
            new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string?, string?>("username", username),
                new KeyValuePair<string?, string?>("password", password),
                new KeyValuePair<string?, string?>("grant_type", "password"),
            }));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthenticationResponse>())!;
    }

    /// <summary>GET /x-api/me/projects/active — active projects for current user</summary>
    public async Task<IEnumerable<ProjectHeader>> GetActiveProjectsAsync()
    {
        var response = await httpClient.GetAsync("/x-api/me/projects/active");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<IEnumerable<ProjectHeader>>())!;
    }

    /// <summary>Like GetFieldsMetadataAsync but returns the raw response without throwing on error statuses.</summary>
    public async Task<HttpResponseMessage> GetFieldsMetadataMessageAsync(int projectId)
        => await httpClient.GetAsync($"/x-game-api/{projectId}/metadata/fields");

    /// <summary>GET произвольного XApi-пути без EnsureSuccessStatusCode — для проверок тел ошибок.</summary>
    public async Task<HttpResponseMessage> GetRawAsync(string path)
        => await httpClient.GetAsync(path);

    /// <summary>GET /x-game-api/{projectId}/metadata/fields — project fields metadata</summary>
    public async Task<ProjectFieldsMetadata> GetFieldsMetadataAsync(int projectId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/metadata/fields");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProjectFieldsMetadata>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/masters — active masters of the project</summary>
    public async Task<ProjectMaster[]> GetMastersAsync(int projectId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/masters");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProjectMaster[]>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/groups — active character groups of the project</summary>
    public async Task<ProjectOverviewGroup[]> GetGroupsAsync(int projectId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/groups");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProjectOverviewGroup[]>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/characters — character list</summary>
    public async Task<IEnumerable<CharacterHeader>> GetCharactersAsync(int projectId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/characters");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<IEnumerable<CharacterHeader>>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/characters/{characterId}/ — character details</summary>
    public async Task<CharacterInfo> GetCharacterAsync(int projectId, int characterId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/characters/{characterId}/");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CharacterInfo>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/characters/by-ids?ids=... — details for several characters at once</summary>
    public async Task<IReadOnlyList<CharacterInfo>> GetCharactersByIdsAsync(int projectId, params int[] characterIds)
    {
        var query = string.Join("&", characterIds.Select(id => $"ids={id}"));
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/characters/by-ids?{query}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<CharacterInfo>>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/characters/search?name=... — search characters by name</summary>
    public async Task<IReadOnlyList<CharacterSearchResult>> SearchCharactersAsync(int projectId, string name)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/characters/search?name={Uri.EscapeDataString(name)}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<CharacterSearchResult>>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/groups/{groupId}/characters — details for all characters of a group</summary>
    public async Task<IReadOnlyList<CharacterInfo>> GetGroupCharactersAsync(int projectId, int groupId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/groups/{groupId}/characters");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<CharacterInfo>>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/checkin/allclaims — claims ready for check-in</summary>
    public async Task<IEnumerable<ClaimHeaderInfo>> GetCheckInClaimsAsync(int projectId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/checkin/allclaims");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<IEnumerable<ClaimHeaderInfo>>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/checkin/stat — check-in statistics</summary>
    public async Task<CheckInStats> GetCheckInStatsAsync(int projectId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/checkin/stat");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CheckInStats>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/checkin/{claimId}/prepare — can this claim be checked in</summary>
    public async Task<ClaimCheckInValidationResult> PrepareClaimForCheckInAsync(int projectId, int claimId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/checkin/{claimId}/prepare");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClaimCheckInValidationResult>())!;
    }

    /// <summary>Like PrepareClaimForCheckInAsync but returns the HTTP status code instead of throwing</summary>
    public async Task<System.Net.HttpStatusCode> PrepareClaimForCheckInRawAsync(int projectId, int claimId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/checkin/{claimId}/prepare");
        return response.StatusCode;
    }

    /// <summary>GET /x-game-api/{projectId}/claims/{claimId} — claim details</summary>
    public async Task<ClaimDetails> GetClaimAsync(int projectId, int claimId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/claims/{claimId}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClaimDetails>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/claims?... — search claims</summary>
    /// <param name="projectId">Project id</param>
    /// <param name="queryString">Filters, for example <c>status=Declined&amp;characterGroupId=1</c></param>
    public async Task<ClaimSearchResult> SearchClaimsAsync(int projectId, string queryString = "")
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/claims?{queryString}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClaimSearchResult>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/discussions/{discussionId}/comments?... — comments of a claim or forum discussion</summary>
    public async Task<DiscussionComments> GetCommentsAsync(int projectId, int discussionId, string queryString = "")
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/discussions/{discussionId}/comments?{queryString}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DiscussionComments>())!;
    }

    /// <summary>POST /x-game-api/{projectId}/discussions/{discussionId}/comments — add a comment</summary>
    public async Task<AddedComment> AddCommentAsync(int projectId, int discussionId, AddCommentRequest request)
    {
        var response = await AddCommentMessageAsync(projectId, discussionId, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AddedComment>())!;
    }

    /// <summary>
    /// Like AddCommentAsync but returns the raw response without throwing on error statuses.
    /// Body is an arbitrary object, so it can be invalid.
    /// </summary>
    public async Task<HttpResponseMessage> AddCommentMessageAsync(int projectId, int discussionId, object body)
        => await httpClient.PostAsJsonAsync($"/x-game-api/{projectId}/discussions/{discussionId}/comments", body);

    /// <summary>
    /// POST /x-game-api/{projectId}/plots/{plotFolderId} — change title, tags, summary or TODO of a plot.
    /// Returns the raw response; body is an arbitrary object, so it can be invalid.
    /// </summary>
    public async Task<HttpResponseMessage> UpdatePlotMessageAsync(int projectId, int plotFolderId, object body)
        => await httpClient.PostAsJsonAsync($"/x-game-api/{projectId}/plots/{plotFolderId}", body);

    /// <summary>GET /x-api/users/{userId}/ — player info by user id (site admin only)</summary>
    public async Task<PlayerInfo> GetUserInfoAsync(int userId)
    {
        var response = await httpClient.GetAsync($"/x-api/users/{userId}/");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PlayerInfo>())!;
    }

    /// <summary>Like GetUserInfoAsync but returns the raw response without throwing on error statuses.</summary>
    public async Task<HttpResponseMessage> GetUserInfoMessageAsync(int userId)
        => await httpClient.GetAsync($"/x-api/users/{userId}/");

    /// <summary>Like GetUserInfoAsync but returns the HTTP status code instead of throwing</summary>
    public async Task<System.Net.HttpStatusCode> GetUserInfoRawAsync(int userId)
    {
        var response = await httpClient.GetAsync($"/x-api/users/{userId}/");
        return response.StatusCode;
    }

    /// <summary>GET /x-game-api/{projectId}/schedule/all — all scheduled program items</summary>
    public async Task<IReadOnlyList<ProgramItemInfoApi>> GetScheduleAsync(int projectId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/schedule/all");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<ProgramItemInfoApi>>())!;
    }

    /// <summary>GET /x-game-api/{projectId}/schedule — program items with schedule-wide modification time</summary>
    public async Task<ScheduleInfoApi> GetScheduleWithLastModifiedAsync(int projectId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/schedule");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ScheduleInfoApi>())!;
    }

    /// <summary>Like GetScheduleAsync but returns the HTTP status code instead of throwing</summary>
    public async Task<System.Net.HttpStatusCode> GetScheduleRawAsync(int projectId)
    {
        var response = await httpClient.GetAsync($"/x-game-api/{projectId}/schedule/all");
        return response.StatusCode;
    }

    /// <summary>POST /x-game-api/{projectId}/characters — create new character</summary>
    public async Task<CharacterHeader> CreateCharacterAsync(int projectId, CreateCharacterRequest request)
    {
        var response = await httpClient.PostAsJsonAsync($"/x-game-api/{projectId}/characters", request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CharacterHeader>())!;
    }

    /// <summary>POST /x-game-api/{projectId}/characters/{characterId}/settings — change character type and visibility</summary>
    public Task<HttpResponseMessage> SetCharacterSettingsRawAsync(int projectId, int characterId, object request)
        => httpClient.PostAsJsonAsync($"/x-game-api/{projectId}/characters/{characterId}/settings", request);

    /// <summary>POST /x-game-api/{projectId}/characters/{characterId}/fields — set character field values</summary>
    public async Task SetCharacterFieldsAsync(int projectId, int characterId, Dictionary<int, object?> fieldValues)
    {
        var response = await httpClient.PostAsJsonAsync(
            $"/x-game-api/{projectId}/characters/{characterId}/fields", fieldValues);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Like SetCharacterFieldsAsync but returns the HTTP status code instead of throwing</summary>
    public async Task<System.Net.HttpStatusCode> SetCharacterFieldsRawAsync(int projectId, int characterId, Dictionary<int, object?> fieldValues)
    {
        var response = await httpClient.PostAsJsonAsync(
            $"/x-game-api/{projectId}/characters/{characterId}/fields", fieldValues);
        return response.StatusCode;
    }

    public static async Task<XApiClient> CreateXApiClient(HttpClient httpClient, string masterEmail, string masterPassword)
    {
        var xapi = new XApiClient(httpClient);

        // Get JWT token
        var authResponse = await xapi.LoginAsync(masterEmail, masterPassword);

        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authResponse.access_token);
        return xapi;
    }
}
