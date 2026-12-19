namespace JoinRpg.DomainTypes.ProjectMetadata;

public enum ProjectFieldVisibility
{
    MasterOnly,
    PlayerAndMaster,
    Public
}

/// <summary>
/// Перевод между <see cref="ProjectFieldVisibility"/> и парой флагов «публичное» / «видно игроку»,
/// которыми видимость хранится в БД и задаётся в MVC-форме поля.
/// </summary>
public static class ProjectFieldVisibilityExtensions
{
    /// <summary>
    /// Видимость по флагам. Публичное поле, скрытое от игрока, невыразимо — такую комбинацию
    /// вызывающий должен отсечь раньше (её запрещают форма поля и валидация сущности в БД).
    /// </summary>
    /// <exception cref="ArgumentException">Поле публичное, но скрыто от игрока.</exception>
    public static ProjectFieldVisibility FromFlags(bool isPublic, bool canPlayerView)
        => (isPublic, canPlayerView) switch
        {
            (true, true) => ProjectFieldVisibility.Public,
            (false, true) => ProjectFieldVisibility.PlayerAndMaster,
            (false, false) => ProjectFieldVisibility.MasterOnly,
            (true, false) => throw new ArgumentException(
                "Публичное поле не может быть скрыто от игрока.", nameof(canPlayerView)),
        };

    /// <summary>Поле видно всем, включая гостей.</summary>
    public static bool IsPublic(this ProjectFieldVisibility visibility) => visibility == ProjectFieldVisibility.Public;

    /// <summary>Поле видно игроку (как минимум своего персонажа).</summary>
    public static bool CanPlayerView(this ProjectFieldVisibility visibility) => visibility != ProjectFieldVisibility.MasterOnly;
}
