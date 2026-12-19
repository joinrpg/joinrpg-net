using JoinRpg.DomainTypes.Posting;
using JoinRpg.Web.AdminTools.Advertisement;

namespace JoinRpg.Blazor.Client.ApiClients;

public class PostingChannelHttpClient(HttpClient httpClient, CsrfTokenProvider csrfTokenProvider) : IPostingChannelClient
{
    public async Task<ResolvedTelegramTargetDto> ResolveLink(string link)
        => await (await httpClient.GetAsync($"webapi/PostingChannel/ResolveLink?link={Uri.EscapeDataString(link)}"))
            .ReadFromJsonOrThrowProblem<ResolvedTelegramTargetDto>();

    public async Task<ChannelAccessDto> CheckAccess(PostingChannelIdentification channelId)
        => await (await httpClient.GetAsync($"webapi/PostingChannel/CheckAccess?channelId={channelId.Value}"))
            .ReadFromJsonOrThrowProblem<ChannelAccessDto>();

    public async Task CreateChannel(CreateChannelRequest request)
    {
        await csrfTokenProvider.SetCsrfToken(httpClient);
        var threadParameter = request.Target.MessageThreadId is { } threadId ? $"&messageThreadId={threadId.Value}" : "";
        var response = await httpClient.PostAsync(
            $"webapi/PostingChannel/CreateChannel?chatId={request.Target.ChatId.Value}&name={Uri.EscapeDataString(request.Name)}{threadParameter}",
            content: null);

        // Отказ (чат занят, бот не в чате и т.п.) диалог показывает как есть
        await response.EnsureSuccessOrThrowProblem();
    }
}
