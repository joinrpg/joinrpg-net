using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Advertisement;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DataModel.Mocks.Fakes;

/// <summary>
/// Репозиторий проектов поверх списков, которые задаёт тест, — общий для всех тестовых проектов.
/// </summary>
/// <remarks>
/// Спецификации не применяет: отдаёт списки как есть. Методы, которые пока никому не понадобились,
/// бросают <see cref="NotSupportedException"/>.
/// </remarks>
public sealed class FakeProjectRepository : IProjectRepository
{
    public IReadOnlyCollection<ProjectWithUpdateDateDto> BlockedProjects { get; init; } = [];

    /// <summary>Ответ <see cref="GetProjectsBySpecification"/> на любую спецификацию.</summary>
    public IReadOnlyCollection<ProjectShortInfo> Projects { get; init; } = [];

    /// <summary>Ответ <see cref="GetPersonalizedProjectsBySpecification"/> на любую спецификацию.</summary>
    public IReadOnlyCollection<ProjectPersonalizedInfo> PersonalizedProjects { get; init; } = [];

    public Task<IReadOnlyCollection<ProjectWithUpdateDateDto>> GetBlockedProjects() => Task.FromResult(BlockedProjects);
    public Task<ProjectShortInfo[]> GetProjectsBySpecification(ProjectListSpecification projectListSpecification) => Task.FromResult(Projects.ToArray());
    public Task<ProjectPersonalizedInfo[]> GetPersonalizedProjectsBySpecification(PersonalizedProjectListSpecification projectListSpecification) => Task.FromResult(PersonalizedProjects.ToArray());

    public void Dispose() { }

    public Task<Project> GetProjectAsync(int project) => throw new NotSupportedException();
    public Task<CharacterGroup?> GetGroupAsync(CharacterGroupIdentification characterGroupId) => throw new NotSupportedException();
    public Task<CharacterGroup?> LoadGroupWithTreeAsync(int projectId, int? characterGroupId = null) => throw new NotSupportedException();
    public Task<IList<CharacterGroup>> LoadGroups(IReadOnlyCollection<CharacterGroupIdentification> groupIds) => throw new NotSupportedException();
    public Task<Project> GetProjectWithFinances(int projectid) => throw new NotSupportedException();
    public Task<Project> GetProjectForFinanceSetup(int projectid) => throw new NotSupportedException();
    public Task<Guid?> GetMasterExportToken(ProjectIdentification projectId, UserIdentification userId) => throw new NotSupportedException();
    public Task<bool> IsActiveMasterExportToken(ProjectIdentification projectId, Guid token) => throw new NotSupportedException();
    public Task<ICollection<Character>> GetCharacterByGroups(IReadOnlyCollection<CharacterGroupIdentification> characterGroupIds) => throw new NotSupportedException();
    public Task<IReadOnlyDictionary<ProjectIdentification, DateOnly>> GetLastUpdateDates(IReadOnlyCollection<ProjectIdentification> projectIds) => throw new NotSupportedException();
    public Task<IReadOnlyCollection<ProjectWithUpdateDateDto>> GetStaleProjects(DateTime inActiveSince) => throw new NotSupportedException();
    public Task<IReadOnlyCollection<FormerMasterCandidate>> GetFormerMasterCandidates() => throw new NotSupportedException();
    public Task<bool> HasActiveProjects() => throw new NotSupportedException();
    public Task<ProjectPersonalizedInfo[]> GetProjectsByIds(UserIdentification? userId, ProjectIdentification[] ids) => throw new NotSupportedException();
    public Task<IReadOnlyCollection<ProjectAdvertisementCandidate>> GetPublicProjectsOpenForHotRoleAdvertisement(IReadOnlySet<JoinRpg.Common.PrimitiveTypes.Region>? regions = null) => throw new NotSupportedException();
    public Task<IReadOnlyCollection<ProjectAdvertisementCandidate>> GetPublicProjectsOpenedForClaimsInLastWeek(IReadOnlySet<JoinRpg.Common.PrimitiveTypes.Region>? regions = null) => throw new NotSupportedException();
}
