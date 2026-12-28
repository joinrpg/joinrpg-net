using JoinRpg.DomainTypes.SiteBanners;

namespace JoinRpg.Services.Interfaces;

/// <summary>
/// Объявления администрации на всех страницах сайта (ADR034). Все операции — только для администратора сайта.
/// </summary>
public interface ISiteBannerService
{
    /// <summary>
    /// Опубликовать новый баннер. Он заменяет предыдущий баннер той же аудитории и показывается всем в ней,
    /// в том числе закрывшим прошлый. Сменить аудиторию потом нельзя.
    /// </summary>
    /// <param name="mastersOnly">Только для мастеров, на страницах их проектов.</param>
    Task Publish(string text, bool mastersOnly);

    /// <summary>Поправить текст текущего баннера. Тем, кто его уже закрыл, он снова не покажется.</summary>
    /// <exception cref="SiteBannerNotCurrentException">Баннер снят или заменён новым.</exception>
    Task ChangeText(SiteBannerIdentification bannerId, string text);

    /// <summary>Снять текущий баннер с показа. Предыдущий при этом не возвращается.</summary>
    /// <exception cref="SiteBannerNotCurrentException">Баннер снят или заменён новым.</exception>
    Task Withdraw(SiteBannerIdentification bannerId);
}
