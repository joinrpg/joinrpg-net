using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.WebApi;

namespace JoinRpg.IdPortal.Test.WebApi;

public class ConnectedAppsViewServiceTest
{
    [Theory]
    [InlineData(ProjectLifecycleStatus.ActiveClaimsOpen, true, ConnectedAppProjectState.Active)]
    [InlineData(ProjectLifecycleStatus.Archived, true, ConnectedAppProjectState.Archived)]
    [InlineData(ProjectLifecycleStatus.ActiveClaimsOpen, false, ConnectedAppProjectState.NotMaster)]
    [InlineData(ProjectLifecycleStatus.Archived, false, ConnectedAppProjectState.NotMaster)]
    public void Project_StateDependsOnStatusAndAccess(
        ProjectLifecycleStatus status, bool isMaster, ConnectedAppProjectState expected)
    {
        var id = new ProjectIdentification(1);
        var project = new ProjectPersonalizedInfo(id, status, PublishPlot: false, new ProjectName("Проект"), ActiveClaimsCount: 0,
            HasMyClaims: false, HasMyMasterAccess: isMaster, LastKogdaIgraId: null, IsPublicProject: true);

        ConnectedAppsViewService.ToViewModel(id, project)
            .ShouldBe(new ConnectedAppProjectViewModel(1, "Проект", expected));
    }

    [Fact]
    public void MissingProject_IsUnavailable()
        => ConnectedAppsViewService.ToViewModel(new ProjectIdentification(4), project: null)
            .ShouldBe(new ConnectedAppProjectViewModel(4, Name: null, ConnectedAppProjectState.Unavailable));
}
