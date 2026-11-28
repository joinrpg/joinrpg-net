using JoinRpg.DomainTypes.Posting;

namespace JoinRpg.Services.Interfaces.Posting;

public enum ChannelAccessStatus
{
    HasAccess,
    NotMember,
    NoPostingRights,
    Unknown,
}

/// <summary>
/// Результат проверки доступа сервисного аккаунта (бота) к каналу публикации.
/// <see cref="ChannelAccessStatus.Unknown"/> — проверка не удалась (сеть, таймаут,
/// неожиданный ответ API), это не то же самое, что отсутствие доступа.
/// </summary>
public record ChannelAccess(ChannelAccessStatus Status, string? Reason)
{
    public static ChannelAccess HasAccess { get; } = new(ChannelAccessStatus.HasAccess, null);

    public static ChannelAccess Unknown(string reason) => new(ChannelAccessStatus.Unknown, reason);
}

/// <summary>
/// Операции контроля над каналом публикации конкретного вида (Telegram и т.д.).
/// </summary>
public interface IChannelControlService
{
    Task<ChannelAccess> CheckAccess(CancellationToken cancellationToken);
}

public interface IChannelControlServiceFactory
{
    /// <summary>Строит control service по виду канала. null — вид не поддерживается или настройки некорректны.</summary>
    IChannelControlService? Create(PostingChannelSettings settings);
}
