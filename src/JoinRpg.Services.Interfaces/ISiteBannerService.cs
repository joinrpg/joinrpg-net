using JoinRpg.DomainTypes.SiteBanners;

namespace JoinRpg.Services.Interfaces;

/// <summary>
/// Объявления администрации на всех страницах сайта (ADR034). Все операции — только для администратора сайта.
/// </summary>
public interface ISiteBannerService
{
    /// <summary>Опубликовать новый баннер. Он заменяет предыдущий и показывается всем, в том числе закрывшим прошлый.</summary>
    Task Publish(string text);

    /// <summary>Поправить текст текущего баннера. Тем, кто его уже закрыл, он снова не покажется.</summary>
    /// <exception cref="SiteBannerNotCurrentException">Баннер снят или заменён новым.</exception>
    Task ChangeText(SiteBannerIdentification bannerId, string text);

    /// <summary>Снять текущий баннер с показа. Предыдущий при этом не возвращается.</summary>
    /// <exception cref="SiteBannerNotCurrentException">Баннер снят или заменён новым.</exception>
    Task Withdraw(SiteBannerIdentification bannerId);
}
