using JoinRpg.Common.PrimitiveTypes.Users;

namespace JoinRpg.DomainTypes.SiteBanners;

[TypedEntityId(ShortName = "SiteBanner")]
public partial record SiteBannerIdentification(int Value);

/// <summary>
/// Объявление администрации на страницах сайта (ADR034).
/// </summary>
/// <param name="MastersOnly">Только для мастеров: показывается на страницах проектов, где пользователь — мастер.</param>
/// <param name="WithdrawnAt">Когда баннер сняли с показа; <c>null</c> — не снимали.</param>
public record SiteBannerInfo(
    SiteBannerIdentification BannerId,
    MarkdownString Text,
    bool MastersOnly,
    DateTimeOffset CreatedAt,
    UserInfoHeader CreatedBy,
    DateTimeOffset? WithdrawnAt)
{
    /// <summary>Предел длины текста: баннер висит над каждой страницей, подробности — по ссылке.</summary>
    public const int MaxTextLength = 1000;
}
