namespace JoinRpg.Data.Interfaces;

/// <summary>
/// Роль, описание и ключи мастера для внешних приложений — для страницы мастеров и списка мастеров в x-game-api и MCP.
/// В слепок ProjectInfo не входят (ADR019, §4): больше нигде не нужны, а описание бывает длинным.
/// </summary>
public record ProjectMasterProfileDto(
    UserIdentification UserId,
    MasterRoleTitle Role,
    MarkdownString? Description,
    IReadOnlyCollection<MasterExternalKey> ExternalKeys);

public interface IProjectMasterProfileRepository
{
    /// <summary>Профили действующих мастеров проекта.</summary>
    Task<IReadOnlyCollection<ProjectMasterProfileDto>> GetMasterProfiles(ProjectIdentification projectId);

    /// <summary>
    /// Профиль мастера в любом статусе — чтобы при возвращении бывшего мастера предзаполнить форму прежним профилем.
    /// </summary>
    Task<ProjectMasterProfileDto?> GetMasterProfile(ProjectIdentification projectId, UserIdentification userId);
}
