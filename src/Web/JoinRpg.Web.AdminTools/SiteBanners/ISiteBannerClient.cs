using System.ComponentModel.DataAnnotations;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.SiteBanners;

namespace JoinRpg.Web.AdminTools.SiteBanners;

/// <summary>
/// Управление объявлениями на всех страницах сайта (ADR034).
/// </summary>
public interface ISiteBannerClient
{
    /// <summary>Несколько последних баннеров каждой аудитории, новые сверху.</summary>
    Task<IReadOnlyList<SiteBannerViewModel>> GetLatest();

    Task Publish(SiteBannerPublishRequest request);

    Task ChangeText(SiteBannerIdentification bannerId, SiteBannerTextRequest request);

    Task Withdraw(SiteBannerIdentification bannerId);
}

/// <param name="Text">Исходный markdown — для правки.</param>
/// <param name="TextHtml">Готовый HTML, уже прошедший санитайзер.</param>
/// <param name="MastersOnly">Только для мастеров, на страницах их проектов.</param>
/// <param name="IsCurrent">Показывается сейчас: последний у своей аудитории и не снятый.</param>
public record SiteBannerViewModel(
    SiteBannerIdentification BannerId,
    string Text,
    string TextHtml,
    bool MastersOnly,
    DateTimeOffset CreatedAt,
    UserLinkViewModel CreatedBy,
    DateTimeOffset? WithdrawnAt,
    bool IsCurrent);

/// <summary>Текст баннера: и форма в админке, и тело запроса.</summary>
public class SiteBannerTextRequest
{
    [Required(ErrorMessage = "Укажите текст")]
    [MaxLength(SiteBannerInfo.MaxTextLength, ErrorMessage = "Текст не должен быть длиннее {1} символов")]
    [Display(Name = "Текст")]
    public string Text { get; set; } = "";
}

/// <summary>Новый баннер. Аудитория задаётся только при публикации.</summary>
public class SiteBannerPublishRequest : SiteBannerTextRequest
{
    [Display(Name = "Только для мастеров", Description = "Увидят только мастера, на страницах своих проектов. Потом изменить нельзя")]
    public bool MastersOnly { get; set; }
}
