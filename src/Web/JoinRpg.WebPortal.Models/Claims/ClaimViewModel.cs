using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Common.WebComponents;
using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.Domain.Access;
using JoinRpg.Domain.Problems;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Interfaces;
using JoinRpg.Markdown;
using JoinRpg.Web.Claims;
using JoinRpg.Web.Comments;
using JoinRpg.Web.Models.Accommodation;
using JoinRpg.Web.Models.Characters;
using JoinRpg.Web.Models.Claims;
using JoinRpg.Web.Models.Plot;

namespace JoinRpg.Web.Models;

public class ClaimViewModel
{
    public int ClaimId => ClaimIdentification.ClaimId;
    public int ProjectId => ClaimIdentification.ProjectId;

    public ClaimIdentification ClaimIdentification { get; }

    [DisplayName("Игрок")]
    public UserLinkViewModel Player { get; }

    public UserIdentification PlayerId { get; }

    [Display(Name = "Статус заявки")]
    public ClaimFullStatusView Status { get; set; }

    public bool IsMyClaim { get; }

    public bool HasMasterAccess { get; }
    public bool CanManageThisClaim { get; }
    /// <summary>
    /// Можно ли менять проживание — то же правило, что у операций с проживанием, включая поправку на статус заявки
    /// </summary>
    public bool CanChangeRooms { get; }
    public bool ProjectActive { get; }
    /// <summary>
    /// Обсуждение заявки на доменном снимке (ADR026, шаг 8) — его рисует <c>ClaimDiscussion</c>.
    /// </summary>
    public DiscussionViewModel Discussion { get; }

    public int CharacterId { get; }
    public bool HasBlockingOtherClaimsForThisCharacter { get; }
    /// <summary>
    /// Другие активные заявки этого игрока в проекте (кроме текущей) — предупреждение при принятии
    /// заявки перечисляет их ссылками (#6089).
    /// </summary>
    public OtherClaimsWarning OtherClaimsFromThisPlayer { get; }
    /// <summary>
    /// Утверждённые заявки этого игрока, блокирующие восстановление отклонённой — те же, что считает
    /// <see cref="ClaimValidator.CanRestoreClaim"/> для <see cref="RestoreBlockedByOtherApprovedClaim"/> (#6089).
    /// </summary>
    public OtherClaimsWarning RestoreBlockingClaims { get; }

    /// <summary>
    /// Восстановить заявку нельзя: у игрока уже принята другая, а проект разрешает только одного
    /// персонажа. Выводится из <see cref="RestoreBlockingClaims"/> (критерий тот же, что проверяет
    /// сервер — <see cref="ClaimValidator.EnsureCanRestoreClaim"/>).
    /// </summary>
    public bool RestoreBlockedByOtherApprovedClaim { get; }

    [ReadOnly(true), DisplayName("Входит в группы")]
    public CharacterParentGroupsViewModel ParentGroups { get; set; }

    public PlotDisplayViewModel Plot { get; }

    [Display(Name = "Ответственный мастер")]
    public UserIdentification ResponsibleMasterId { get; set; } = null!;

    [Display(Name = "Ответственный мастер"), ReadOnly(true)]
    public UserLinkViewModel ResponsibleMaster { get; }

    [ReadOnly(true)]
    public bool HasOtherApprovedClaim { get; }

    public CustomFieldsViewModel Fields { get; }

    public CharacterNavigationViewModel Navigation { get; }

    [Display(Name = "Взнос")]
    public ClaimFeeViewModel ClaimFee { get; set; }

    /// <summary>Виджет «Проблемы заявки»: что видит текущий зритель.</summary>
    public ClaimProblemsPanelModel ProblemsPanel { get; }

    public UserProfileDetailsViewModel PlayerDetails { get; set; }

    [ReadOnly(true)]
    public bool CharacterAutoCreated { get; }

    [ReadOnly(true)]
    public bool CharacterActive { get; }

    [ReadOnly(true)]
    public bool AllowToSetGroups { get; }

    public RequestedSensitiveDataView RequestedSensitiveData { get; }
    public ClaimSensitiveData SensitiveData { get; }

    /// <param name="claim">
    /// EF-сущность той же заявки. Пока нужна тому, чего нет в агрегате (ADR021, шаг 6):
    /// комментариям, финансовым операциям, полям, ответственному мастеру как <see cref="User"/>,
    /// проживанию.
    /// </param>
    /// <param name="claimInfo">Заявка вместе с персонажем и профилем игрока (ADR021).</param>
    /// <param name="playerInfo">
    /// Полный профиль игрока со связями: предупреждениям о других заявках и карточке нужны его
    /// <see cref="UserInfoExtended.ActiveClaims"/>, а <see cref="ClaimInfo.Player"/> несёт профиль
    /// без связей (лёгкий <see cref="UserInfo"/>, #6350) — страница догружает его одиночным запросом.
    /// </param>
    /// <param name="discussion">Обсуждение заявки, уже собранное для текущего пользователя (ADR026).</param>
    /// <param name="claimFee">Блок взноса, уже собранный для текущего пользователя.</param>
    /// <param name="otherClaimsHeaders">
    /// Заголовки активных заявок игрока в этом проекте (включая текущую) — источник имён для
    /// предупреждений, перечисляющих другие заявки игрока (#6089).
    /// </param>
    public ClaimViewModel(ICurrentUserAccessor currentUser,
        Claim claim,
      ClaimInfo claimInfo,
      UserInfoExtended playerInfo,
      IReadOnlyCollection<ClaimWithPlayer> otherClaimsHeaders,
      DiscussionViewModel discussion,
      IReadOnlyCollection<PlotTextDto> plotElements,
      IClaimProblemValidator problemValidator,
      ClaimFeeViewModel claimFee,
      ClaimAccommodationViewModel? accommodationModel,
      ILinkRenderer linkRenderer,
      IReadOnlyDictionary<UserIdentification, UserInfoHeader> fieldUsers,
      UserProfileDetailsBuilder cardBuilder)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(claimInfo);
        ArgumentNullException.ThrowIfNull(playerInfo);
        ArgumentNullException.ThrowIfNull(discussion);
        if (claim.GetId() != claimInfo.ClaimId)
        {
            throw new ArgumentException(
                $"Claim entity {claim.GetId()} does not match claim info {claimInfo.ClaimId}", nameof(claimInfo));
        }
        if (playerInfo.UserId != claimInfo.Claim.PlayerId)
        {
            throw new ArgumentException(
                $"Profile of user {playerInfo.UserId} is passed for claim {claimInfo.ClaimId} of player {claimInfo.Claim.PlayerId}", nameof(playerInfo));
        }

        var projectInfo = claimInfo.ProjectInfo;
        var characterInfo = claimInfo.Character;
        var claimData = claimInfo.Claim;

        ClaimIdentification = claimInfo.ClaimId;
        AllowToSetGroups = projectInfo.GroupTree.AllowToSetGroups;
        Discussion = discussion;
        HasMasterAccess = projectInfo.HasMasterAccess(currentUser);
        CanManageThisClaim = claimData.ResponsibleMasterId == currentUser.UserIdentification
            || projectInfo.HasMasterAccess(currentUser, Permission.CanManageClaims);
        CanChangeRooms = claimInfo.ClaimInCharacter.CanChangeAccommodation(currentUser.UserIdentificationOrDefault);
        IsMyClaim = claimData.PlayerId == currentUser.UserIdentificationOrDefault;
        Player = new UserLinkViewModel(playerInfo.ToUserInfoHeader());
        PlayerId = claimData.PlayerId;
        ProjectName = projectInfo.ProjectName.Value;
        Status = ClaimStatusBuilders.CreateFullStatus(
            claimData,
            AccessArgumentsFactory.Create(claimInfo, currentUser.UserIdentificationOrDefault));
        CharacterId = characterInfo.Id.CharacterId;
        CharacterActive = characterInfo.IsActive;
        CharacterAutoCreated = characterInfo.AutoCreated;

        HasBlockingOtherClaimsForThisCharacter = claimInfo.ClaimInCharacter.HasOtherClaimsForThisCharacter();
        HasOtherApprovedClaim = characterInfo.ApprovedClaimId is not null && characterInfo.ApprovedClaimId != claimInfo.ClaimId;

        // Предупреждения перечисляют другие заявки игрока ссылками (#6089). Показываем предупреждение
        // при принятии, только пока принятие отклонит конкурентов: у утверждённой заявки они уже
        // отклонены, а где разрешено несколько персонажей — не отклонятся. Заявки «на паузе» в списке
        // нет: конкурентом для StrictlyOneCharacter они не являются, вернуть такую заявку в работу
        // при утверждённой другой не даст ClaimValidator.EnsureCanRestoreClaim.
        OtherClaimsFromThisPlayer = OtherClaimsWarning.ForApproveClaim(
            otherClaimsHeaders, claimInfo.ClaimId, !claimData.IsApproved && projectInfo.ClaimSettings.StrictlyOneCharacter);
        // Критерий блокировки — тот же, что у ClaimValidator.CanRestoreClaim (StrictlyOneCharacter +
        // UserClaimInfo.IsApproved), но флаг выводим из того же перечня, что рисуется: иначе при
        // рассинхроне снимков предупреждение отрисовалось бы с пустым списком. Сервер всё равно
        // проверяет EnsureCanRestoreClaim при восстановлении.
        RestoreBlockingClaims = OtherClaimsWarning.ForRestoreClaim(
            otherClaimsHeaders, claimInfo.ClaimId, playerInfo.ActiveClaims, projectInfo.ClaimSettings.StrictlyOneCharacter);
        RestoreBlockedByOtherApprovedClaim = RestoreBlockingClaims.HasClaims;

        ResponsibleMasterId = claimData.ResponsibleMasterId;
        ResponsibleMaster = new UserLinkViewModel(projectInfo.GetMasterById(claimData.ResponsibleMasterId).UserInfo);
        Fields = new CustomFieldsViewModel(currentUser.UserId, claim, projectInfo, fieldUsers);
        Navigation =
            CharacterNavigationViewModel.FromClaim(characterInfo,
                claimInfo.ClaimId,
                currentUser.UserIdentification,
                CharacterNavigationPage.Claim);
        Validator = new ClaimCheckInValidator(claimInfo, problemValidator);
        ProblemsPanel = ClaimProblemsPanelModel.Create(claimInfo, problemValidator, Validator, HasMasterAccess, IsMyClaim);
        // playerInfo уже прочитан репозиторием одним запросом. Старый claim.GetUserInfo() лез
        // по навигациям EF-сущности игрока (Extra, Auth, Allrpg, ExternalLogins, Claims, ProjectAcls),
        // а на ProjectAcls ещё и дёргал .Project по одному на проект — до 48 догрузок за запрос (#4960).
        PlayerDetails = cardBuilder.Build(playerInfo, projectInfo, currentUser.UserIdentificationOrDefault, currentUser.IsAdmin);
        ProjectActive = projectInfo.IsActive;
        CheckInStarted = projectInfo.ProjectCheckInSettings.InProgress;

        AccommodationEnabled = projectInfo.AccommodationSettings.Enabled;

        ClaimFee = claimFee;

        ParentGroups = new CharacterParentGroupsViewModel(characterInfo, HasMasterAccess);

        Plot = new PlotDisplayViewModel(plotElements,
            currentUser,
            characterInfo,
            linkRenderer);
        AccommodationModel = accommodationModel;

        RequestedSensitiveData = RequestedSensitiveDataView.From(projectInfo.ProfileRequirementSettings);
        // Из уже загруженного профиля в ClaimInfo, а не по ленивой навигации claim.Player.Extra.
        SensitiveData = claimInfo.SensitiveData;
    }

    public bool CheckInStarted { get; }
    public ClaimCheckInValidator Validator { get; }
    public bool AccommodationEnabled { get; }
    public string ProjectName { get; set; }
    public ClaimAccommodationViewModel? AccommodationModel { get; }
}
