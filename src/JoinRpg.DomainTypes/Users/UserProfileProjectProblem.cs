using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Users;

/// <summary>
/// Незаполненный элемент профиля пользователя в контексте требований конкретного проекта.
/// </summary>
public record UserProfileProjectProblem(UserProfileItemType ItemType, ProblemSeverity Severity);

/// <summary>
/// Сопоставляет незаполненные элементы профиля (<see cref="UserProfileItemsCalculator"/>)
/// с требованиями проекта (<see cref="ProjectProfileRequirementSettings"/>), выдавая единый
/// список проблем с severity. Дальше каждый потребитель сам решает, как их использовать —
/// маппит в <c>AddClaimForbideReason</c>, в <c>ClaimProblemType</c> и т.д., дополнительно
/// фильтруя по необходимости (например, только Required).
/// </summary>
public static class UserProfileProblemsCalculator
{
    public static IReadOnlyCollection<UserProfileProjectProblem> GetProblems(
        UserInfoExtended userInfo,
        ProjectProfileRequirementSettings requirementSettings,
        bool sensitiveDataAccessAllowed = true)
        => GetProblems(userInfo.GetMissingItems(), requirementSettings, sensitiveDataAccessAllowed);

    /// <param name="missingItems">Незаполненные элементы профиля (<see cref="UserProfileItemsCalculator.GetMissingItems"/>).</param>
    /// <param name="requirementSettings">Требования конкретного проекта к профилю.</param>
    /// <param name="sensitiveDataAccessAllowed">
    /// Разрешён ли доступ к паспорту/адресу регистрации — это факт о заявке
    /// (<c>claim.PlayerAllowedSenstiveData</c>), а не о профиле, поэтому не входит в
    /// <see cref="UserProfileItemType"/> и передаётся отдельно. Пока доступа нет, паспорт/адрес
    /// не считаются недостающими — вызывающая сторона показывает вместо этого отдельную проблему
    /// про отсутствие доступа (см. <c>ClaimContactsMissingFilter</c>).
    /// </param>
    internal static IReadOnlyCollection<UserProfileProjectProblem> GetProblems(
        IReadOnlyCollection<UserProfileItemType> missingItems,
        ProjectProfileRequirementSettings requirementSettings,
        bool sensitiveDataAccessAllowed = true)
    {
        List<UserProfileProjectProblem> problems = [];

        AddIfMissing(UserProfileItemType.Telegram, ToSeverity(requirementSettings.RequireTelegram));
        AddIfMissing(UserProfileItemType.Vkontakte, ToSeverity(requirementSettings.RequireVkontakte));
        AddIfMissing(UserProfileItemType.Phone, ToSeverity(requirementSettings.RequirePhone));
        AddIfMissing(UserProfileItemType.RealName, ToSeverity(requirementSettings.RequireRealName));

        if (sensitiveDataAccessAllowed)
        {
            AddIfMissing(UserProfileItemType.Passport, ToSensitiveDataSeverity(requirementSettings.RequirePassport));
            AddIfMissing(UserProfileItemType.RegistrationAddress, ToSensitiveDataSeverity(requirementSettings.RequireRegistrationAddress));
            AddIfMissing(UserProfileItemType.BirthDate, ToSensitiveDataSeverity(requirementSettings.RequireBirthDate));
        }

        return problems;

        void AddIfMissing(UserProfileItemType itemType, ProblemSeverity? severity)
        {
            if (missingItems.Contains(itemType) && severity is { } s)
            {
                problems.Add(new UserProfileProjectProblem(itemType, s));
            }
        }
    }

    /// <summary>
    /// Паспорт/адрес регистрации мастер может только «запросить» (в настройках это
    /// <see cref="MandatoryStatus.Recommended"/>), обязательными они не бывают. Но раз мастер их
    /// запросил, а игрок дал доступ и не заполнил — это полноценная проблема заявки, а не подсказка:
    /// иначе она не попадает в «Проблемные заявки». Подачу заявки это не блокирует —
    /// <c>ClaimValidator</c> паспорт/адрес не проверяет.
    /// </summary>
    private static ProblemSeverity? ToSensitiveDataSeverity(MandatoryStatus requirement)
        => requirement == MandatoryStatus.Optional ? null : ProblemSeverity.Warning;

    internal static ProblemSeverity? ToSeverity(MandatoryStatus requirement) => requirement switch
    {
        MandatoryStatus.Optional => null,
        MandatoryStatus.Recommended => ProblemSeverity.Hint,
        MandatoryStatus.Required => ProblemSeverity.Warning,
        _ => throw new ArgumentOutOfRangeException(nameof(requirement)),
    };
}
