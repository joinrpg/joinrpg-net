using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.Services.Interfaces;

namespace JoinRpg.Web.Models.Money;

/// <summary>
/// Данные, нужные строкам списка операций: заголовки заявок с игроками и авторы операций.
/// Загружаются пачкой на весь список, чтобы строка не ходила за навигациями операции.
/// </summary>
/// <param name="PlayerProfiles">
/// Полные профили игроков — только для выгрузки, где нужны контакты. При показе страницы <c>null</c>:
/// профиль тяжёлый, а странице хватает заголовка.
/// </param>
public record FinOperationListData(
    IReadOnlyDictionary<ClaimIdentification, ClaimWithPlayer> Claims,
    IReadOnlyDictionary<UserIdentification, UserInfoHeader> Authors,
    IReadOnlyDictionary<UserIdentification, UserInfoExtended>? PlayerProfiles = null);

public class FinOperationListViewModel(
    ProjectInfo projectInfo,
    IUriService urlHelper,
    IReadOnlyCollection<FinanceOperation> operations,
    FinOperationListData data,
    UserIdentification? currentUser) : IOperationsAwareView
{
    public IReadOnlyCollection<FinOperationListItemViewModel> Items { get; } = operations
          .OrderByDescending(f => f.CommentId)
          .Select(f => new FinOperationListItemViewModel(
              f,
              data.Claims[new ClaimIdentification(f.ProjectId, f.ClaimId)],
              data.Authors[new UserIdentification(f.Comment.AuthorUserId)],
              data.PlayerProfiles?[data.Claims[new ClaimIdentification(f.ProjectId, f.ClaimId)].Player.UserId],
              urlHelper,
              projectInfo,
              currentUser))
          .ToArray();

    IReadOnlyCollection<ClaimIdentification> IOperationsAwareView.ClaimIds { get; } = [.. operations.Select(c => new ClaimIdentification(c.ProjectId, c.ClaimId)).Distinct()];

    IReadOnlyCollection<CharacterIdentification> IOperationsAwareView.CharacterIds => [];
    int? IOperationsAwareView.ProjectId { get; } = projectInfo.ProjectId;
    bool IOperationsAwareView.ShowCharacterCreateButton => false;

    string? IOperationsAwareView.InlineTitle => "Список финансовых операций";

    public string? CountString => CountHelper.DisplayCount(Items.Count, "операция", "операции", "операций");
}
