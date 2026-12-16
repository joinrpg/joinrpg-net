using JoinRpg.Web.AdminTools;

namespace JoinRpg.Blazor.Client.ApiClients;

public class ProjectAdminHttpClient(HttpClient httpClient, CsrfTokenProvider csrfTokenProvider) : IProjectAdminClient
{
    public async Task CloseProject(ProjectIdentification projectId)
    {
        await csrfTokenProvider.SetCsrfToken(httpClient);
        var response = await httpClient.PostAsync($"webapi/ProjectAdmin/CloseProject?projectId={projectId.Value}", content: null);

        // Отказ сервера диалог показывает администратору как есть
        await response.EnsureSuccessOrThrowProblem();
    }
}
