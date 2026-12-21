namespace JoinRpg.Web.ProjectCommon.CurrentUser;

/// <summary>Права текущего пользователя в проекте страницы.</summary>
/// <param name="ProjectId">Проект, к которому относятся права.</param>
/// <param name="Permissions">Права мастера — как <see cref="ProjectMasterInfo.Permissions"/>: у любого
/// активного мастера есть <see cref="Permission.None"/>. Пусто — не мастер (игрок или аноним).</param>
public sealed record ProjectAccessDto(ProjectIdentification ProjectId, IReadOnlyCollection<Permission> Permissions);
