using JoinRpg.DomainTypes;
using JoinRpg.WebPortal.Managers.Projects;

namespace JoinRpg.WebPortal.Managers.Test.Projects;

/// <summary>
/// Раздел «Куда поехать» на главной: только игры, куда можно подать заявку (#6893).
/// </summary>
public class ProjectListManagerTests
{
    [Theory]
    [InlineData(ProjectLifecycleStatus.ActiveClaimsClosed)]
    [InlineData(ProjectLifecycleStatus.Blocked)]
    public async Task LoadHomeModel_ProjectNotAcceptingClaims_IsSkippedAndTakesNoPlace(ProjectLifecycleStatus status)
    {
        var manager = CreateManager(
            Project(1, status, activeClaims: 100),
            Project(2, ProjectLifecycleStatus.ActiveClaimsOpen, activeClaims: 10),
            Project(3, ProjectLifecycleStatus.ActiveClaimsOpen, activeClaims: 20));

        var model = await manager.LoadHomeModel(maxProjects: 2);

        model.AllProjects.Select(p => p.ProjectId.Value).ShouldBe([3, 2]);
        model.HasMoreProjects.ShouldBeFalse();
    }

    [Fact]
    public async Task LoadHomeModel_MoreOpenProjectsThanFit_HasMoreProjects()
    {
        var manager = CreateManager(
            Project(1, ProjectLifecycleStatus.ActiveClaimsOpen, activeClaims: 10),
            Project(2, ProjectLifecycleStatus.ActiveClaimsOpen, activeClaims: 20));

        var model = await manager.LoadHomeModel(maxProjects: 1);

        model.AllProjects.Select(p => p.ProjectId.Value).ShouldBe([2]);
        model.HasMoreProjects.ShouldBeTrue();
    }

    [Fact]
    public async Task LoadHomeModel_MyProjectWithClosedClaims_IsStillShown()
    {
        var repository = new FakeProjectRepository
        {
            PersonalizedProjects =
            [
                new ProjectPersonalizedInfo(
                    new ProjectIdentification(1), ProjectLifecycleStatus.ActiveClaimsClosed, PublishPlot: false, new ProjectName("Моя игра"),
                    ActiveClaimsCount: 5, HasMyClaims: true, HasMyMasterAccess: false, LastKogdaIgraId: null, IsPublicProject: true),
            ],
        };
        var manager = new ProjectListManager(repository, new FakeCurrentUserAccessor(1));

        var model = await manager.LoadHomeModel(maxProjects: 1);

        model.MyProjects.Select(p => p.ProjectId.Value).ShouldBe([1]);
    }

    private static ProjectListManager CreateManager(params ProjectShortInfo[] projects)
        => new(new FakeProjectRepository { Projects = projects }, new FakeCurrentUserAccessor(1));

    private static ProjectShortInfo Project(int id, ProjectLifecycleStatus status, int activeClaims)
        => new(new ProjectIdentification(id), status, PublishPlot: false, new ProjectName($"Игра {id}"), activeClaims, KiLinks: null);
}
