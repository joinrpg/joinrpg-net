using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.ProjectCommon.CurrentUser;

namespace JoinRpg.Web.ProjectCommon.Test.CurrentUser;

public class CurrentProjectAccessStateTest
{
    private static readonly ProjectIdentification ProjectId = new(1);

    [Fact]
    public void WithoutStateNoAccess()
        => new CurrentProjectAccessState().HasMasterAccess(ProjectId).ShouldBeFalse();

    [Fact]
    public void MasterHasOnlyGrantedPermissions()
    {
        var state = new CurrentProjectAccessState { Access = new(ProjectId, [Permission.None, Permission.CanManageMoney]) };

        state.HasMasterAccess(ProjectId).ShouldBeTrue();
        state.HasMasterAccess(ProjectId, Permission.CanManageMoney).ShouldBeTrue();
        state.HasMasterAccess(ProjectId, Permission.CanGrantRights).ShouldBeFalse();
    }

    [Fact]
    public void NotMasterHasNoAccess()
        => new CurrentProjectAccessState { Access = new(ProjectId, []) }.HasMasterAccess(ProjectId).ShouldBeFalse();

    [Fact]
    public void AccessToOtherProjectIsUnknown()
    {
        var state = new CurrentProjectAccessState { Access = new(ProjectId, [Permission.None]) };

        state.HasMasterAccess(new ProjectIdentification(2)).ShouldBeFalse();
    }
}
