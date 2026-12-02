using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.Interfaces;
using JoinRpg.Web.Claims;

namespace JoinRpg.Web.Models.ClaimList;

/// <param name="currentUserId"></param>
/// <param name="claims">заявки.</param>
/// <param name="roomNames">
/// Комнаты заявок по планам поселения (ADR022): заявки, которых здесь нет, не расселены.
/// </param>
public class ClaimListForExportViewModel(
    ICurrentUserAccessor currentUserId,
    IReadOnlyList<ClaimInfo> claims,
    IReadOnlyDictionary<ClaimIdentification, string> roomNames)
{
    public IReadOnlyList<ClaimListItemForExportViewModel> Items { get; } = claims
          .Select(c => ClaimListBuilder.BuildItemForExport(
              currentUserId,
              c,
              roomNames.GetValueOrDefault(c.ClaimId)))
          .ToList();
}
public record class ClaimListItemForExportViewModel(
    [property: Display(Name = "Имя")] string Name,
    [property: Display(Name = "Игрок")] UserLinkViewModel Player,
    [property: Display(Name = "Игра")] string ProjectName,
    [property: Display(Name = "Статус")] ClaimFullStatusView ClaimFullStatusView,
    [property: Display(Name = "Обновлена"), UIHint("EventTime")] DateTime? UpdateDate,
    [property: Display(Name = "Создана"), UIHint("EventTime")] DateTime? CreateDate,
    [property: Display(Name = "Дата заезда")] DateTime? CheckInDate,
    [property: Display(Name = "Ответственный")] UserLinkViewModel Responsible,

    [property: Display(Name = "Уплачено")] int FeePaid,
    [property: Display(Name = "Осталось")] int FeeDue,
    [property: Display(Name = "Итого взнос")] int TotalFee,
    UserLinkViewModel? LastModifiedBy,
    ClaimIdentification ClaimId,
    [property: Display(Name = "Тип поселения")] string? AccomodationType,
    [property: Display(Name = "Комната")] string? RoomName,
    [property: Display(Name = "Льготник")] bool PreferentialFeeUser,
    [property: Display(Name = "Паспортные данные")] string? PassportData,
    [property: Display(Name = "Адрес")] string? RegistrationAddress,
    // Парсер выгрузки DRP эту колонку не узнаёт: она попадает в кандидаты в поля проекта (см. MasterExportColumns).
    // «игрока» — чтобы не дублировать заголовок частого поля проекта «Дата рождения».
    [property: Display(Name = "Дата рождения игрока")] DateOnly? BirthDate,
    IReadOnlyCollection<FieldWithValue> FieldValues,
    // Доменный UserInfoExtended вместо EF-сущности User: выгрузке нужны имя, почта и контакты, и все они
    // приезжают загруженными пачкой, без ленивых навигаций на каждую строку.
    // Display нужен затем, что имя свойства становится префиксом заголовков колонок игрока
    // в выгрузке, а мастеру не на что смотреть в «FullPlayer».
    [property: Display(Name = "Игрок")] UserInfoExtended FullPlayer
    ) : ILinkable
{
    #region Implementation of ILinkable

    LinkType ILinkable.LinkType => LinkType.Claim;
    string ILinkable.Identification => ClaimId.ClaimId.ToString();
    int? ILinkable.ProjectId => ClaimId.ProjectId;

    #endregion
}
