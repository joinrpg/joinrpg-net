namespace JoinRpg.Common.WebInfrastructure;

/// <summary>
/// Имена хостов приложений JoinRpg без схемы (секция <c>JoinRpgHostNames</c>).
/// </summary>
public class JoinRpgHostNamesOptions
{
    /// <summary>
    /// Основной сайт, например <c>joinrpg.ru</c>.
    /// </summary>
    public required string MainHost { get; set; }

    /// <summary>
    /// Портал аккаунтов, например <c>id.joinrpg.ru</c>.
    /// </summary>
    public required string IdHost { get; set; }

    /// <summary>
    /// Хост сервиса КогдаИгры.
    /// </summary>
    public required string KogdaIgraHost { get; set; }

    /// <summary>
    /// Хост сервиса рейтинга.
    /// </summary>
    public required string RatingHost { get; set; }
}
