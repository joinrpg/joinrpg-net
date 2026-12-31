using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.Interfaces;

namespace JoinRpg.IdPortal.WebApi;

internal class ConnectedAppsViewService(
    IConnectedAppsService connectedAppsService,
    IProjectRepository projectRepository,
    ICurrentUserAccessor currentUserAccessor) : IConnectedAppsClient
{
    public async Task<IReadOnlyList<ConnectedAppViewModel>> GetAppsAsync()
    {
        var user = currentUserAccessor.UserIdentification;
        var apps = await connectedAppsService.GetConnectedAppsAsync(user);

        var projectIds = apps.SelectMany(app => app.ProjectIds).Distinct().ToArray();
        var projects = projectIds.Length > 0
            ? (await projectRepository.GetProjectsByIds(user, projectIds)).ToDictionary(p => p.ProjectId)
            : [];

        return [.. apps.Select(app => new ConnectedAppViewModel(
            app.ApplicationId,
            app.DisplayName,
            app.CimdHost,
            OAuthScopeMapper.ToScopeSet(app.Scopes),
            app.IsLongTerm,
            [.. app.ProjectIds.Select(id => ToViewModel(id, projects.GetValueOrDefault(id)))],
            app.GrantedAt))];
    }

    public Task RevokeAsync(string applicationId)
        => connectedAppsService.RevokeAsync(currentUserAccessor.UserIdentification, applicationId);

    internal static ConnectedAppProjectViewModel ToViewModel(ProjectIdentification projectId, ProjectPersonalizedInfo? project)
        => new(projectId.Value, project?.ProjectName.Value, project switch
        {
            null => ConnectedAppProjectState.Unavailable,
            { HasMyMasterAccess: false } => ConnectedAppProjectState.NotMaster,
            { Active: false } => ConnectedAppProjectState.Archived,
            _ => ConnectedAppProjectState.Active,
        });
}
