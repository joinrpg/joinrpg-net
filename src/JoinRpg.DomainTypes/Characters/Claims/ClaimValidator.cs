using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.DomainTypes.Users;

namespace JoinRpg.DomainTypes.Characters.Claims;

/// <summary>
/// Правила, по которым заявку можно или нельзя создать на персонажа либо перенести на него.
/// </summary>
public static class ClaimValidator
{
    /// <summary>
    /// Считает все причины запрета и отбрасывает те, которые не мешают этой операции.
    /// </summary>
    /// <param name="userInfo">
    /// Игрок, на которого оформляется заявка. При мастерских операциях это не тот, кто выполняет
    /// операцию: правила про контакты и уже поданные заявки относятся к игроку. <c>null</c> —
    /// если игрок неизвестен (например при построении списка доступных персонажей); тогда правила
    /// про игрока не считаются.
    /// </param>
    /// <param name="movedClaim">
    /// Переносимая заявка — только для операций переноса; для <see cref="ClaimOperation.MoveToSecondRole"/>
    /// это заявка, из которой игрок выходит на вторую роль.
    /// </param>
    public static IReadOnlyCollection<ClaimForbiddenReason> Validate(
        IClaimTarget target,
        UserInfoExtended? userInfo,
        UserClaimInfo? movedClaim,
        ProjectInfo projectInfo,
        ClaimOperation operation)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(projectInfo);

        var byMaster = operation.PerformedByMaster();

        // Обходимые мастером причины выбрасываются ДО фильтра по фатальности. Наоборот нельзя:
        // фатальный ProjectClaimsClosed сначала вытеснил бы Busy и Npc, а потом ушёл бы сам как
        // обходимый — и мастер смог бы пригласить игрока на занятую роль.
        var reasons = ValidateImpl(target, userInfo, movedClaim, projectInfo, operation)
            .Select(ClaimForbiddenReason.For)
            .Where(reason => !(byMaster && reason.MasterCanOverride))
            .ToList();

        // Пока проект в архиве или не принимает заявки, разбираться с занятостью роли и
        // контактами игрока бессмысленно — показываем только фатальное.
        var fatal = reasons.Where(reason => reason.IsFatal).ToList();
        return fatal.Count > 0 ? fatal : reasons;
    }

    /// <summary>
    /// Можно ли игроку подать заявку на этого персонажа — то есть показывать ли кнопку «Заявиться».
    /// </summary>
    /// <remarks>
    /// Операция — <see cref="ClaimOperation.DisplayForPlayer"/>: мастерские послабления дали бы
    /// «заявиться можно» в проекте с закрытым приёмом заявок. Игрок неизвестен, поэтому правила
    /// про его контакты и уже поданные заявки здесь не считаются — они видны на самой форме.
    /// </remarks>
    public static bool IsAvailableForPlayer(IClaimTarget target, ProjectInfo projectInfo)
        => Validate(target, userInfo: null, movedClaim: null, projectInfo, ClaimOperation.DisplayForPlayer).Count == 0;

    /// <inheritdoc cref="Validate(IClaimTarget, UserInfoExtended?, UserClaimInfo?, ProjectInfo, ClaimOperation)" />
    public static IReadOnlyCollection<ClaimForbiddenReason> Validate(
        CharacterInfo character,
        UserInfoExtended? userInfo,
        UserClaimInfo? movedClaim,
        ClaimOperation operation)
        => Validate(character, userInfo, movedClaim, character.ProjectInfo, operation);

    /// <inheritdoc cref="IsAvailableForPlayer(IClaimTarget, ProjectInfo)" />
    public static bool IsAvailableForPlayer(CharacterInfo character)
        => IsAvailableForPlayer(character, character.ProjectInfo);

    private static IEnumerable<AddClaimForbideReason> ValidateImpl(
        IClaimTarget target,
        UserInfoExtended? userInfo,
        UserClaimInfo? movedClaim,
        ProjectInfo projectInfo,
        ClaimOperation operation)
    {
        if (ValidateProject(projectInfo) is AddClaimForbideReason projectReason)
        {
            yield return projectReason;
        }

        if (target.ApprovedClaimId is not null)
        {
            yield return AddClaimForbideReason.Busy;
        }

        if (!target.IsActive)
        {
            yield return AddClaimForbideReason.CharacterInactive;
        }

        var characterType = target.CharacterTypeInfo.CharacterType;

        switch (characterType)
        {
            case CharacterType.Player:
                break;
            case CharacterType.NonPlayer:
                yield return AddClaimForbideReason.Npc;
                break;
            case CharacterType.Slot:
                if (target.CharacterTypeInfo.SlotLimit == 0)
                {
                    yield return AddClaimForbideReason.SlotsExhausted;
                }
                break;
        }

        // У NPC флаг всегда снят, но для него уже есть своя причина — вторая только зашумит.
        if (characterType != CharacterType.NonPlayer && !target.CharacterTypeInfo.IsAcceptingClaims)
        {
            yield return AddClaimForbideReason.ByInvitationOnly;
        }

        // Вторая роль тоже приходит с исходной заявкой, а та обязана быть зарегистрированной (это
        // проверяет сама операция) — и новая заявка выдаётся утверждённой. Утверждённой заявке на
        // шаблоне не место: персонаж из шаблона создаётся при принятии.
        if (movedClaim?.IsApproved == true && characterType == CharacterType.Slot)
        {
            yield return AddClaimForbideReason.ApprovedClaimMovedToSlot;
        }

        // Вторую роль, наоборот, выдают только с зарегистрированной заявки.
        if (operation.IsMove() && movedClaim?.Status == ClaimStatus.CheckedIn)
        {
            yield return AddClaimForbideReason.CheckedInClaimCantBeMoved;
        }

        if (userInfo is not null)
        {
            // Каждая заявка на шаблон при утверждении становится отдельным персонажем, так что вторая
            // заявка на тот же шаблон — не дубль, а ещё одна роль (например, второе мероприятие на
            // конвенте). Запрещать её имеет смысл, только если утвердить можно лишь одну заявку.
            var allowsManyClaimsOnTarget = characterType == CharacterType.Slot
                && !projectInfo.ClaimSettings.StrictlyOneCharacter;

            if (!allowsManyClaimsOnTarget && target.HasActiveClaimOf(userInfo.UserId))
            {
                yield return AddClaimForbideReason.AlreadySent;
            }

            // Вторая роль по определению оставляет игроку утверждённые заявки на выбывших ролях:
            // А → Б → В даёт на шаге Б → В утверждённую заявку на А, и запрещать это нельзя.
            // Отличить выбывшую роль от живой по UserClaimInfo нельзя, а до #4744 правило для второй
            // роли не считалось вовсе — так что запретом мы бы ничего не вернули, только сломали цепочку.
            if (projectInfo.ClaimSettings.StrictlyOneCharacter
                && operation != ClaimOperation.MoveToSecondRole
                && HasOtherApprovedClaim(userInfo, projectInfo, movedClaim))
            {
                yield return AddClaimForbideReason.OnlyOneCharacter;
            }

            foreach (var reason in ValidateContacts(projectInfo, userInfo))
            {
                yield return reason;
            }
        }
    }

    /// <summary>
    /// У игрока уже есть утверждённая заявка в этом проекте — не считая той, которую переносим.
    /// </summary>
    private static bool HasOtherApprovedClaim(UserInfoExtended userInfo, ProjectInfo projectInfo, UserClaimInfo? movedClaim)
        => userInfo.ActiveClaims.Any(claim =>
            claim.ProjectId == projectInfo.ProjectId
            && claim.IsApproved
            && claim.ClaimId != movedClaim?.ClaimId);

    private static IEnumerable<AddClaimForbideReason> ValidateContacts(ProjectInfo projectInfo, UserInfoExtended userInfo)
    {
        // На этапе подачи/переноса заявки согласия на чувствительные данные ещё не существует —
        // claim.PlayerAllowedSenstiveData появляется только у уже созданной заявки, а спрашивать
        // его на этом шаге не у чего. Поэтому паспорт/адрес регистрации здесь не проверяются
        // (sensitiveDataAccessAllowed: false) — это не факт "доступа нет", а факт "вопрос ещё не
        // задавался". Missing-паспорт может заблокировать отображение уже поданной заявки
        // (см. ClaimContactsMissingFilter), но не подачу новой.
        var problems = UserProfileProblemsCalculator.GetProblems(userInfo, projectInfo.ProfileRequirementSettings, sensitiveDataAccessAllowed: false);

        // Заявку блокируют только обязательные (Required => Warning) требования — Recommended (Hint) не мешает подать заявку.
        foreach (var problem in problems.Where(p => p.Severity == ProblemSeverity.Warning))
        {
            yield return ToAddClaimForbideReason(problem.ItemType);
        }
    }

    // Passport/RegistrationAddress/BirthDate сюда на практике не долетают — ValidateContacts зовёт
    // GetProblems с sensitiveDataAccessAllowed: false, так что эти три варианта недостижимы.
    // Ветки оставлены ради полноты (см. тест ...IsDefinedForEveryUserProfileItemType) — как и
    // остальные exhaustive-switch'и в этом файле, на случай если UserProfileItemType когда-нибудь
    // будет собираться откуда-то ещё.
    internal static AddClaimForbideReason ToAddClaimForbideReason(UserProfileItemType itemType) => itemType switch
    {
        UserProfileItemType.Telegram => AddClaimForbideReason.TelegramMissing,
        UserProfileItemType.Vkontakte => AddClaimForbideReason.VkontakteMissing,
        UserProfileItemType.Phone => AddClaimForbideReason.PhoneMissing,
        UserProfileItemType.RealName => AddClaimForbideReason.RealNameMissing,
        UserProfileItemType.Passport => AddClaimForbideReason.PassportMissing,
        UserProfileItemType.RegistrationAddress => AddClaimForbideReason.RegistrationAddressMissing,
        UserProfileItemType.BirthDate => AddClaimForbideReason.BirthDateMissing,
        _ => throw new ArgumentOutOfRangeException(nameof(itemType)),
    };

    private static AddClaimForbideReason? ValidateProject(ProjectInfo project)
        => project.ProjectStatus switch
        {
            ProjectLifecycleStatus.ActiveClaimsOpen => null,
            ProjectLifecycleStatus.Archived => AddClaimForbideReason.ProjectNotActive,
            ProjectLifecycleStatus.ActiveClaimsClosed => AddClaimForbideReason.ProjectClaimsClosed,
            ProjectLifecycleStatus.Blocked => AddClaimForbideReason.ProjectBlocked,
            _ => throw new NotImplementedException(),
        };

    /// <summary>
    /// Бросает исключение, если заявку создать нельзя.
    /// </summary>
    /// <param name="userInfo">
    /// Игрок, на которого оформляется заявка. При <see cref="ClaimOperation.AddByMaster"/> это не
    /// тот, кто выполняет операцию.
    /// </param>
    /// <param name="sourceClaim">
    /// Заявка, из которой создаётся новая, — только для <see cref="ClaimOperation.MoveToSecondRole"/>.
    /// </param>
    public static void EnsureCanAddClaim(
        IClaimTarget target, UserInfoExtended userInfo, UserClaimInfo? sourceClaim, ProjectInfo projectInfo, ClaimOperation operation)
        => ThrowIfForbidden(
            Validate(target, userInfo, sourceClaim, projectInfo, operation),
            sourceClaim,
            projectInfo);

    /// <summary>
    /// Бросает исключение, если заявку нельзя перенести на этого персонажа.
    /// </summary>
    /// <param name="userInfo">Игрок, которому принадлежит переносимая заявка.</param>
    public static void EnsureCanMoveClaim(
        IClaimTarget target, UserClaimInfo movedClaim, UserInfoExtended userInfo, ProjectInfo projectInfo)
        => ThrowIfForbidden(
            Validate(target, userInfo, movedClaim, projectInfo, ClaimOperation.MoveByMaster),
            movedClaim,
            projectInfo);

    /// <summary>
    /// Можно ли вернуть заявку в работу — из листа ожидания или из отклонённых.
    /// </summary>
    /// <remarks>
    /// Заявка «на паузе» не считается конкурентом для <see cref="ProjectClaimSettings.StrictlyOneCharacter"/>:
    /// она не мешает подать или утвердить другую заявку того же игрока. Поэтому правило стоит на выходе
    /// из паузы — вернуть такую заявку в работу при уже утверждённой другой нельзя. Иначе у игрока
    /// оказалось бы две живые заявки в проекте, где разрешён только один персонаж. Отклонённой заявки
    /// это касается точно так же.
    /// </remarks>
    /// <param name="userInfo">Игрок, которому принадлежит восстанавливаемая заявка.</param>
    public static bool CanRestoreClaim(UserClaimInfo restoredClaim, UserInfoExtended userInfo, ProjectInfo projectInfo)
        => !(projectInfo.ClaimSettings.StrictlyOneCharacter
            && HasOtherApprovedClaim(userInfo, projectInfo, restoredClaim));

    /// <summary>
    /// Бросает исключение, если заявку нельзя вернуть в работу.
    /// </summary>
    /// <inheritdoc cref="CanRestoreClaim" path="/remarks"/>
    /// <inheritdoc cref="CanRestoreClaim" path="/param"/>
    public static void EnsureCanRestoreClaim(UserClaimInfo restoredClaim, UserInfoExtended userInfo, ProjectInfo projectInfo)
    {
        if (!CanRestoreClaim(restoredClaim, userInfo, projectInfo))
        {
            throw new OnlyOneApprovedClaimException();
        }
    }

    /// <inheritdoc cref="EnsureCanAddClaim(IClaimTarget, UserInfoExtended, UserClaimInfo?, ProjectInfo, ClaimOperation)" />
    public static void EnsureCanAddClaim(
        CharacterInfo character, UserInfoExtended userInfo, UserClaimInfo? sourceClaim, ClaimOperation operation)
        => EnsureCanAddClaim(character, userInfo, sourceClaim, character.ProjectInfo, operation);

    /// <inheritdoc cref="EnsureCanMoveClaim(IClaimTarget, UserClaimInfo, UserInfoExtended, ProjectInfo)" />
    public static void EnsureCanMoveClaim(
        CharacterInfo character, UserClaimInfo movedClaim, UserInfoExtended userInfo)
        => EnsureCanMoveClaim(character, movedClaim, userInfo, character.ProjectInfo);

    private static void ThrowIfForbidden(
        IReadOnlyCollection<ClaimForbiddenReason> reasons, UserClaimInfo? movedClaim, ProjectInfo projectInfo)
    {
        if (reasons.Count > 0)
        {
            ThrowForReason(reasons.First(), movedClaim, projectInfo);
        }
    }

    /// <summary>
    /// Бросает исключение, соответствующее причине запрета.
    /// </summary>
    /// <param name="claim">
    /// Переносимая заявка — нужна только для <see cref="ClaimWrongStatusException"/>.
    /// </param>
    internal static void ThrowForReason(ClaimForbiddenReason reason, UserClaimInfo? claim, ProjectInfo projectInfo)
    {
        throw reason.Kind switch
        {
            AddClaimForbideReason.ProjectNotActive => new ProjectDeactivatedException(projectInfo.ProjectId),
            AddClaimForbideReason.ProjectBlocked => new ProjectBlockedException(projectInfo.ProjectId),

            AddClaimForbideReason.ProjectClaimsClosed or AddClaimForbideReason.SlotsExhausted
                or AddClaimForbideReason.Busy or AddClaimForbideReason.Npc or AddClaimForbideReason.CharacterInactive
                or AddClaimForbideReason.ByInvitationOnly
                    => new ClaimTargetIsNotAcceptingClaimsException(),

            AddClaimForbideReason.AlreadySent => new ClaimAlreadyPresentException(),
            AddClaimForbideReason.OnlyOneCharacter => new OnlyOneApprovedClaimException(),

            AddClaimForbideReason.ApprovedClaimMovedToSlot or AddClaimForbideReason.CheckedInClaimCantBeMoved
                => new ClaimWrongStatusException(claim!.ClaimId, claim.Status),

            AddClaimForbideReason.RealNameMissing or AddClaimForbideReason.PhoneMissing or
            AddClaimForbideReason.TelegramMissing or AddClaimForbideReason.VkontakteMissing or
            AddClaimForbideReason.PassportMissing or AddClaimForbideReason.RegistrationAddressMissing or
            AddClaimForbideReason.BirthDateMissing => new InsufficientContactsException(),

            _ => new ArgumentOutOfRangeException(nameof(reason), reason.Kind, message: null),
        };
    }
}
