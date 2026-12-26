using JoinRpg.Common.PrimitiveTypes.Users;

namespace JoinRpg.DomainTypes.SiteBanners;

[TypedEntityId(ShortName = "SiteBanner")]
public partial record SiteBannerIdentification(int Value);

/// <summary>
/// Объявление администрации на всех страницах сайта (ADR034).
/// </summary>
/// <param name="WithdrawnAt">Когда баннер сняли с показа; <c>null</c> — не снимали.</param>
public record SiteBannerInfo(
    SiteBannerIdentification BannerId,
    MarkdownString Text,
    DateTimeOffset CreatedAt,
    UserInfoHeader CreatedBy,
    DateTimeOffset? WithdrawnAt)
{
    /// <summary>Предел длины текста: баннер висит над каждой страницей, подробности — по ссылке.</summary>
    public const int MaxTextLength = 1000;
}
