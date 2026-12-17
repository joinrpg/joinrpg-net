using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.ProjectCommon.Projects;

namespace JoinRpg.Web.Claims.Test;

/// <summary>
/// Простая заглушка <see cref="IProjectUriLocator"/> для bUnit-тестов:
/// в репозитории нет библиотеки для мокирования (Moq/NSubstitute), поэтому пишем вручную.
/// </summary>
internal sealed class FakeProjectUriLocator : IProjectUriLocator
{
    private static Uri UriFor(ProjectIdentification projectId, string suffix)
        => new($"https://example.org/projects/{projectId.Value}/{suffix}");

    public Uri GetMyClaimUri(ProjectIdentification projectId) => UriFor(projectId, "my-claim");

    public Uri GetAddClaimUri(ProjectIdentification projectId) => UriFor(projectId, "add-claim");

    public Uri GetCreatePlotUri(ProjectIdentification projectId) => UriFor(projectId, "create-plot");

    public Uri GetRolesListUri(ProjectIdentification projectId) => UriFor(projectId, "roles");

    public Uri GetCaptainCabinetUri(ProjectIdentification projectId) => UriFor(projectId, "captain-cabinet");

    public Uri GetUnblockUri(ProjectIdentification projectId) => UriFor(projectId, "unblock");

    public Uri GetCreateCharacterUri(ProjectIdentification projectId) => UriFor(projectId, "create-character");

    public Uri GetMassMailUri(ProjectIdentification projectId, IReadOnlyCollection<ClaimIdentification> claimIds)
        => UriFor(projectId, "mass-mail");

    public Uri GetPrintCharactersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds)
        => UriFor(projectId, "print-characters");

    public Uri GetPrintBadgesUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds)
        => UriFor(projectId, "print-badges");

    public Uri GetPrintHandoutUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds)
        => UriFor(projectId, "print-handout");

    public Uri GetPrintStickersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds)
        => UriFor(projectId, "print-stickers");

    public Uri GetRoleGridEditUri(ProjectRolesListIdentification rolesListId)
        => UriFor(rolesListId.ProjectId, "edit-grid");

    public Uri GetRoleGridPrintUri(ProjectRolesListIdentification rolesListId)
        => UriFor(rolesListId.ProjectId, "print-grid");

    public Uri GetClassicRoleGridPrintUri(ProjectIdentification projectId, CharacterGroupIdentification? groupId, bool hotOnly)
        => UriFor(projectId, "print-classic-grid");
}
