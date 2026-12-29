using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DataModel.Mocks.Fakes;

/// <summary>
/// Профили мастеров из <see cref="MockedProject"/> — отбирает как настоящий репозиторий.
/// </summary>
public sealed class FakeProjectMasterProfileRepository(MockedProject mock) : IProjectMasterProfileRepository
{
    public Task<IReadOnlyCollection<ProjectMasterProfileDto>> GetMasterProfiles(ProjectIdentification projectId)
        => Task.FromResult<IReadOnlyCollection<ProjectMasterProfileDto>>(
            [.. Acls(projectId).Where(acl => acl.IsActive).Select(ToDto)]);

    public Task<ProjectMasterProfileDto?> GetMasterProfile(ProjectIdentification projectId, UserIdentification userId)
        => Task.FromResult(Acls(projectId).Where(acl => acl.UserId == userId.Value).Select(ToDto).SingleOrDefault());

    private IEnumerable<ProjectAcl> Acls(ProjectIdentification projectId)
        => mock.Project.ProjectAcls.Where(acl => acl.ProjectId == projectId.Value);

    private static ProjectMasterProfileDto ToDto(ProjectAcl acl) => new(
        new UserIdentification(acl.UserId),
        new MasterRoleTitle(acl.Role),
        MarkdownString.FromOptional(acl.Description.Contents),
        acl.ExternalKeys);
}
