using System.Diagnostics.CodeAnalysis;
using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Markdown;
using JoinRpg.Web.Claims;
// В JoinRpg.DataModel есть своя ProjectDetails (EF-сущность), здесь нужна доменная.
using ProjectDetails = JoinRpg.DomainTypes.ProjectMetadata.ProjectDetails;

namespace JoinRpg.Web.Models;

public class AddClaimViewModel : IProjectIdAware
{
    public int ProjectId { get; set; }

    public ProjectIdentification ProjectIdentification => new ProjectIdentification(ProjectId);
    public ProjectLifecycleStatus ProjectLifecycleStatus { get; private set; }

    // Всё, что заполняет Fill, до его вызова пусто: при POST модель сначала создаёт биндер.
    public string? ProjectName { get; set; }

    public JoinHtmlString? ClaimApplyRules { get; set; }

    public int CharacterId { get; set; }

    [DisplayName("Заявка")]
    public string? TargetName { get; set; }

    public bool IsSlot { get; set; }

    public IReadOnlyCollection<ClaimForbiddenReason>? ValidationStatus
    {
        get;
        private set;
    }

    [Display(Name = "Комментарий к заявке",
         Description = "Все, что вы хотите сообщить мастерам дополнительно"),
     UIHint("MarkdownString")]
    public string? ClaimText { get; set; }

    [ReadOnly(true)]
    public CustomFieldsViewModel? Fields { get; private set; }

    public bool WarnForAnotherClaim { get; private set; }

    public static AddClaimViewModel Create(
        CharacterInfo character,
        UserInfoExtended userInfo,
        ProjectDetails projectDetails,
        IReadOnlyDictionary<UserIdentification, UserInfoHeader> fieldUsers)
        => new AddClaimViewModel { CharacterId = character.Id.CharacterId }
            .Fill(character, userInfo, projectDetails, fieldUsers);

    public RequestedSensitiveDataView RequestedSensitiveData { get; private set; } = new(false, false, false);

    // Пояснение зависит от того, что запросил проект, — RequestedSensitiveData.ConsentDescription() в разметке.
    [Display(Name = "Предоставить доступ к защищённым данным")]
    public bool SensitiveDataAllowed { get; set; }

    /// <param name="projectDetails">
    /// Нужны ради правил подачи заявки: они большие и в <see cref="ProjectInfo"/> не входят.
    /// <see cref="ProjectInfo"/> берётся из них же — это тот самый экземпляр, к которому привязан
    /// агрегат персонажа.
    /// </param>
    public AddClaimViewModel Fill(
        CharacterInfo claimSource,
        UserInfoExtended userInfo,
        ProjectDetails projectDetails,
        IReadOnlyDictionary<UserIdentification, UserInfoHeader> fieldUsers,
        Dictionary<int, string?>? overrideValues = null)
    {
        var projectInfo = claimSource.ProjectInfo;
        var disallowReasons = ClaimValidator.Validate(
            claimSource, userInfo, movedClaim: null, ClaimOperation.DisplayForPlayer);

        // Фатальная причина означает, что заявку тут не подать в принципе (проект в архиве или
        // приём заявок закрыт) — форму показывать незачем.
        IsProjectRelatedReason = disallowReasons.Any(r => r.IsFatal);

        ProjectLifecycleStatus = projectInfo.ProjectStatus;

        WarnForAnotherClaim = userInfo.ActiveClaims.Any(claim => claim.ProjectId == projectInfo.ProjectId);

        ValidationStatus = disallowReasons;
        ProjectAllowsMultipleCharacters = !projectInfo.ClaimSettings.StrictlyOneCharacter;

        ProjectId = projectInfo.ProjectId.Value;
        ProjectName = projectInfo.ProjectName;
        TargetName = claimSource.CharacterName;
        IsSlot = claimSource.CharacterType == CharacterType.Slot;
        ClaimApplyRules = projectDetails.ClaimApplyRules.ToHtmlString();
        var accessArguments = AccessArgumentsFactory.CreateForAdd(claimSource, userInfo.UserId);
        HasMasterAccess = accessArguments.MasterAccess;

        Fields = CustomFieldsViewModel.ForAddClaim(claimSource, accessArguments.WithoutMasterAccess(), fieldUsers, overrideValues);
        RequestedSensitiveData = RequestedSensitiveDataView.From(projectInfo.ProfileRequirementSettings);
        return this;
    }

    public bool CanSendClaim() => ValidationStatus is { Count: 0 };

    /// <summary>
    /// Показывать ли поля формы. Мастеру форма показывается всегда — это его способ посмотреть,
    /// что увидит игрок, не открывая приём заявок (кнопка «посмотреть форму заявки» на странице
    /// полей). Отправить заявку он от этого не сможет: см. <see cref="CanSendClaim"/>, а на
    /// сервере — проверку в <c>ClaimValidator.EnsureCanAddClaim</c>.
    /// </summary>
    [MemberNotNullWhen(true, nameof(Fields))]
    public bool ShowFields => Fields is not null && (CanSendClaim() || HasMasterAccess);

    public bool IsProjectRelatedReason { get; private set; }

    public bool ProjectAllowsMultipleCharacters { get; private set; }

    public bool HasMasterAccess { get; private set; }
}
