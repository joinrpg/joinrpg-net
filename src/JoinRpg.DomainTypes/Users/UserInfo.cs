using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.Users;

/// <summary>
/// Профиль пользователя без связей с проектами: скаляры, контакты, аватар.
/// Связи (заявки, доступы к проектам) — в <see cref="UserInfoExtended"/>.
/// </summary>
public record class UserInfo(
    UserIdentification UserId,
    UserSocialNetworks Social,
    bool IsAdmin,
    UserAvatarSource? SelectedAvatar,
    Email Email,
    bool EmailConfirmed,
    UserFullName UserFullName,
    bool VerifiedProfileFlag,
    string? PhoneNumber,
    bool HasPassword,
    DateOnly? BirthDate = null,
    string? PassportData = null,
    string? RegistrationAddress = null,
    bool IsBastiliaMember = false)
{
    public UserDisplayName DisplayName { get; } = new UserDisplayName(UserFullName, Email);

    public AvatarIdentification? SelectedAvatarId => SelectedAvatar?.Id;

    public UserInfoHeader ToUserInfoHeader() => new(UserId, DisplayName, SelectedAvatarId);

    // Не реализовано
    public bool PhoneNumberConfirmed { get; } = false;

    /// <summary>
    /// Какие элементы профиля не заполнены (без учёта требований конкретного проекта — см.
    /// <see cref="UserProfileProblemsCalculator"/> для сопоставления с проектными настройками).
    /// </summary>
    public IReadOnlyCollection<UserProfileItemType> GetMissingItems()
        => UserProfileItemsCalculator.GetMissingItems(
            hasTelegram: Social.Telegram is not null,
            hasVerifiedVkontakte: Social.Vk?.IsVerified == true,
            PhoneNumber,
            UserFullName,
            PassportData,
            RegistrationAddress,
            BirthDate);

    /// <summary>
    /// Число полных лет на дату <paramref name="today"/>, или null, если дата рождения не указана.
    /// </summary>
    /// <remarks>
    /// В день самого рождения человеку ещё не хватает года: по российской правовой традиции
    /// возраст считается наступившим с 00:00 суток, следующих за днём рождения (см. п. 7
    /// Постановления Пленума Верховного Суда РФ от 01.02.2011 № 1 — в отношении 14/16/18 лет,
    /// но правило общеупотребимо и для иного возраста). Поэтому дата годовщины считается ещё
    /// не наступившей, если она совпадает с <paramref name="today"/>, а не только если она позже.
    /// </remarks>
    public int? GetAgeOn(DateOnly today)
    {
        if (BirthDate is not DateOnly birthDate)
        {
            return null;
        }
        var age = today.Year - birthDate.Year;
        if (birthDate.AddYears(age) >= today)
        {
            age--;
        }
        return age;
    }

    /// <summary>
    /// Есть ровно один способ войти в аккаунт. Привязка Telegram в расчёт не идёт — виджет
    /// умеет только привязывать контакт к уже залогиненному аккаунту, отдельного входа
    /// через него нет (см. <see cref="SocialLink.CanLogin"/>).
    /// </summary>
    public bool HasSingleLoginMethod =>
        (HasPassword ? 1 : 0)
        + Social.SocialLinks.Count(x => x.CanLogin)
        == 1;
}

public record class UserSocialNetworks(
    TelegramSocialLink? Telegram,
    LiveJournalId? LiveJournal,
    int? AllrpgInfoId,
    VkSocialLink? Vk,
    ContactsAccessType SocialNetworksAccess)
{
    public IReadOnlyCollection<SocialLink> SocialLinks { get; } = [.. new SocialLink?[] { Telegram, Vk }.WhereNotNull()];
}
