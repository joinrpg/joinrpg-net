using JoinRpg.DomainTypes.ProjectMetadata;
using static JoinRpg.DomainTypes.Test.ProjectInfoFixture;

namespace JoinRpg.DomainTypes.Test.ProjectMetadata;

/// <summary>
/// Кому настройка <see cref="ProjectCloneSettings"/> разрешает клонировать проект.
/// </summary>
public class ProjectInfoCloneAccessTest
{
    private static readonly UserIdentification Master = new(1);
    private static readonly UserIdentification RemovedMaster = new(2);
    private static readonly UserIdentification Stranger = new(99);

    private static ProjectInfo Build(ProjectCloneSettings cloneSettings, ProjectLifecycleStatus status = ProjectLifecycleStatus.ActiveClaimsOpen)
        => ProjectInfoFixture.Build(
            masters:
            [
                MakeMaster(Master, isOwner: true),
                MakeMaster(RemovedMaster) with { Status = ProjectAclStatus.Removed },
            ],
            projectStatus: status,
            cloneSettings: cloneSettings);

    [Theory]
    [InlineData(ProjectCloneSettings.CloneDisabled, false)]
    [InlineData(ProjectCloneSettings.CanBeClonedByMaster, true)]
    [InlineData(ProjectCloneSettings.CanBeClonedByAnyone, true)]
    public void ActiveMaster(ProjectCloneSettings cloneSettings, bool expected)
        => Build(cloneSettings).CanBeClonedBy(Master).ShouldBe(expected);

    [Theory]
    [InlineData(ProjectCloneSettings.CloneDisabled, false)]
    [InlineData(ProjectCloneSettings.CanBeClonedByMaster, false)]
    [InlineData(ProjectCloneSettings.CanBeClonedByAnyone, true)]
    public void NotMaster(ProjectCloneSettings cloneSettings, bool expected)
    {
        var project = Build(cloneSettings);

        project.CanBeClonedBy(Stranger).ShouldBe(expected);
        project.CanBeClonedBy(RemovedMaster).ShouldBe(expected);
        project.CanBeClonedBy(null).ShouldBe(expected);
    }

    [Fact]
    public void ArchivedProject_CanBeCloned()
        => Build(ProjectCloneSettings.CanBeClonedByMaster, ProjectLifecycleStatus.Archived)
            .CanBeClonedBy(Master).ShouldBeTrue();
}
