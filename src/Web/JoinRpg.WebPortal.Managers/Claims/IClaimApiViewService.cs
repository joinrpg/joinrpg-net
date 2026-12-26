using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Claims;

/// <summary>
/// Общий слой над заявками для x-game-api и MCP-инструментов (ADR012).
/// Каждый метод сам проверяет права мастера — вызывающая сторона может доверять результату.
/// </summary>
public interface IClaimApiViewService
{
    /// <summary>Сколько заявок самое большее вернёт <see cref="SearchClaims"/>.</summary>
    const int MaxSearchResults = 50;

    /// <summary>
    /// Поиск заявок проекта в любом статусе. Свежеобновлённые — первыми.
    /// </summary>
    /// <exception cref="JoinRpgEntityNotFoundException">Группы из фильтра нет в проекте.</exception>
    Task<ClaimSearchResult> SearchClaims(ProjectIdentification projectId, ClaimSearchFilter filter);

    /// <summary>
    /// Заявки по конкретным id одного проекта, в порядке запроса. Заявки, которых в проекте нет,
    /// в результат не попадают — сверить, что нашлось всё, должен вызывающий.
    /// </summary>
    /// <remarks>В <see cref="ClaimDetails"/> есть контакты игрока: LLM-клиентам их отдавать нельзя (#6664).</remarks>
    Task<IReadOnlyCollection<ClaimDetails>> GetClaimsByIds(ProjectIdentification projectId, IReadOnlyCollection<int> claimIds);

    /// <summary>Одна заявка; <c>null</c>, если такой заявки в проекте нет.</summary>
    /// <remarks>Про контакты — см. <see cref="GetClaimsByIds"/>.</remarks>
    Task<ClaimDetails?> GetClaimOrDefault(ClaimIdentification claimId);
}

/// <summary>Условия поиска заявок. Незаданное условие не ограничивает.</summary>
/// <param name="Query">
/// Номер заявки (в том числе «заявка123» и «%заявка123») либо часть имени персонажа, отображаемого
/// имени или ников игрока.
/// </param>
/// <param name="Status">Группа статусов.</param>
/// <param name="CharacterGroupId">Группа персонажей вместе с подгруппами.</param>
/// <param name="ResponsibleMasterUserId">Ответственный мастер заявки.</param>
public record ClaimSearchFilter(
    string? Query = null,
    ClaimStatusFilterEnum Status = ClaimStatusFilterEnum.Any,
    CharacterGroupIdentification? CharacterGroupId = null,
    UserIdentification? ResponsibleMasterUserId = null);
