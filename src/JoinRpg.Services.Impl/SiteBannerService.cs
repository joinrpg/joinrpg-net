using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes.SiteBanners;

namespace JoinRpg.Services.Impl;

/// <inheritdoc />
internal class SiteBannerService(
    IUnitOfWork unitOfWork,
    ICurrentUserAccessor currentUserAccessor,
    TimeProvider timeProvider,
    ILogger<SiteBannerService> logger) : ISiteBannerService
{
    public async Task Publish(string text, bool mastersOnly)
    {
        CheckAdmin();
        unitOfWork.GetSiteBannerWriteRepository().Add(new SiteBannerEntity
        {
            Text = Normalize(text),
            MastersOnly = mastersOnly,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
            CreatedById = currentUserAccessor.UserId,
        });
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation("Админ {AdminUserId} опубликовал баннер", currentUserAccessor.UserId);
    }

    public async Task ChangeText(SiteBannerIdentification bannerId, string text)
    {
        CheckAdmin();
        var normalized = Normalize(text);
        var banner = await LoadCurrent(bannerId);
        banner.Text = normalized;
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation("Админ {AdminUserId} изменил текст баннера {SiteBannerId}", currentUserAccessor.UserId, bannerId.Value);
    }

    public async Task Withdraw(SiteBannerIdentification bannerId)
    {
        CheckAdmin();
        var banner = await LoadCurrent(bannerId);
        banner.WithdrawnAt = timeProvider.GetUtcNow().UtcDateTime;
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation("Админ {AdminUserId} снял баннер {SiteBannerId}", currentUserAccessor.UserId, bannerId.Value);
    }

    // UnitOfWork один на сервис: репозиторий и SaveChanges работают с одним контекстом
    private async Task<SiteBannerEntity> LoadCurrent(SiteBannerIdentification bannerId)
    {
        var repository = unitOfWork.GetSiteBannerWriteRepository();
        // Текущий баннер у каждой аудитории свой
        foreach (var mastersOnly in new[] { false, true })
        {
            if (await repository.LoadLast(mastersOnly) is { WithdrawnAt: null } last && last.SiteBannerId == bannerId.Value)
            {
                return last;
            }
        }
        throw new SiteBannerNotCurrentException(bannerId);
    }

    private void CheckAdmin()
    {
        if (!currentUserAccessor.IsAdmin)
        {
            throw new MustBeAdminException();
        }
    }

    private static string Normalize(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var trimmed = text.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, SiteBannerInfo.MaxTextLength, nameof(text));
        return trimmed;
    }
}
