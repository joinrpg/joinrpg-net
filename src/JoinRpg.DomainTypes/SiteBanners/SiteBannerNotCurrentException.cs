using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.SiteBanners;

/// <summary>
/// Изменить или снять можно только текущий баннер (ADR034): остальные уже никому не показываются.
/// </summary>
public class SiteBannerNotCurrentException(SiteBannerIdentification bannerId)
    : JoinRpgBaseException($"{bannerId} is not the current site banner");
