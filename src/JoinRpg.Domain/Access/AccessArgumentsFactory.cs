
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Interfaces;

namespace JoinRpg.Domain.Access;

public enum CharacterAccessMode
{
    Usual,
    Print,
}

public static class AccessArgumentsFactory
{
    private static bool HasPlayerAccess(this Character character, int? currentUserId)
    {
        ArgumentNullException.ThrowIfNull(character);

        return currentUserId != null && character.ApprovedClaim?.PlayerUserId == currentUserId;
    }

    public static AccessArguments Create(Character character, UserIdentification? user, ProjectInfo projectInfo)
    {
        ArgumentNullException.ThrowIfNull(character);

        var playerIsApprovedClaim = SamePlayerId(user, UserIdentification.FromOptional(character.ApprovedClaim?.PlayerUserId));

        return new AccessArguments(
            MasterAccess: projectInfo.HasMasterAccess(user),
            PlayerAccessToCharacter: playerIsApprovedClaim,
            PlayerAccesToClaim: playerIsApprovedClaim,
            EditAllowed: projectInfo.IsActive,
            GamePlotPublishedToAll: projectInfo.PublishPlot,
            CharacterPublic: character.IsPublic,
            IsCapitan: false,
            CanManageClaim: false);
    }

    /// <summary>
    /// Права на персонажа поверх доменного агрегата (ADR013). <c>ProjectInfo</c> отдельным
    /// параметром не нужен — агрегат несёт его в себе.
    /// </summary>
    public static AccessArguments Create(CharacterInfo character, UserIdentification? user)
    {
        ArgumentNullException.ThrowIfNull(character);

        var playerIsApprovedClaim = SamePlayerId(user, character.ApprovedClaim?.PlayerId);

        return new AccessArguments(
            MasterAccess: character.ProjectInfo.HasMasterAccess(user),
            PlayerAccessToCharacter: playerIsApprovedClaim,
            PlayerAccesToClaim: playerIsApprovedClaim,
            EditAllowed: character.ProjectInfo.IsActive,
            GamePlotPublishedToAll: character.ProjectInfo.PublishPlot,
            CharacterPublic: character.CharacterTypeInfo.IsNamePublic,
            IsCapitan: false,
            CanManageClaim: false);
    }

    public static AccessArguments Create(CharacterInfo character, ICurrentUserAccessor user)
        => Create(character, user.UserIdentificationOrDefault);

    /// <summary>
    /// Права на персонажа поверх агрегата (ADR013) с учётом режима показа.
    /// См. <see cref="CreateForPrint(CharacterInfo, UserIdentification?)"/> про режим печати.
    /// </summary>
    public static AccessArguments Create(CharacterInfo character, ICurrentUserAccessor user, CharacterAccessMode mode)
        => mode switch
        {
            CharacterAccessMode.Usual => Create(character, user),
            CharacterAccessMode.Print => CreateForPrint(character, user.UserIdentificationOrDefault),
            _ => throw new NotImplementedException(),
        };

    /// <summary>
    /// Для печати мы используем режим показа от имени игрока, даже если у нас есть мастерские права.
    /// Версия поверх агрегата (ADR013).
    /// </summary>
    private static AccessArguments CreateForPrint(CharacterInfo character, UserIdentification? userId)
    {
        ArgumentNullException.ThrowIfNull(character);

        var projectInfo = character.ProjectInfo;
        var masterAccess = projectInfo.HasMasterAccess(userId);
        var playerIsApprovedClaim = SamePlayerId(userId, character.ApprovedClaim?.PlayerId);

        return new AccessArguments(
              MasterAccess: false,
              // Not a "player visible", because it could be master that asks to view as player
              PlayerAccessToCharacter: playerIsApprovedClaim || masterAccess,
              PlayerAccesToClaim: character.ApprovedClaim is not null && (playerIsApprovedClaim || masterAccess),
              EditAllowed: projectInfo.IsActive,
              GamePlotPublishedToAll: projectInfo.PublishPlot,
              CharacterPublic: character.CharacterTypeInfo.IsNamePublic,
              IsCapitan: false,
              CanManageClaim: false);
    }

    /// <summary>
    /// Права при сохранении полей: кроме утверждённой заявки самого агрегата учитывается заявка,
    /// в которую идёт сохранение.
    /// </summary>
    /// <param name="character">Персонаж</param>
    /// <param name="claim">
    /// Заявка, в которую сохраняем, или <c>null</c>, если сохранение идёт только в персонажа.
    /// Она может быть ещё не отражена в агрегате: при принятии заявки мастером статус и
    /// <c>ApprovedClaimId</c> проставлены в памяти, но в БД их пока нет. Без этого слагаемого
    /// игрок в этот момент терял бы доступ к своему персонажу.
    /// </param>
    /// <param name="user">Пользователь</param>
    public static AccessArguments Create(CharacterInfo character, CharacterClaimInfo? claim, UserIdentification? user)
    {
        ArgumentNullException.ThrowIfNull(character);

        var playerOfApprovedClaim =
            SamePlayerId(user, character.ApprovedClaim?.PlayerId)
            || (claim is { IsApproved: true } && SamePlayerId(user, claim.PlayerId));

        return new AccessArguments(
            MasterAccess: character.ProjectInfo.HasMasterAccess(user),
            PlayerAccessToCharacter: playerOfApprovedClaim,
            // Доступ к заявке есть у её игрока независимо от того, утверждена ли она.
            PlayerAccesToClaim: claim is null ? playerOfApprovedClaim : SamePlayerId(user, claim.PlayerId),
            EditAllowed: character.ProjectInfo.IsActive,
            GamePlotPublishedToAll: character.ProjectInfo.PublishPlot,
            CharacterPublic: character.CharacterTypeInfo.IsNamePublic,
            IsCapitan: false,
            CanManageClaim: claim is not null && CanManageClaim(character.ProjectInfo, user, claim.ResponsibleMasterId));
    }

    /// <summary>
    /// Права пользователя на существующую заявку (ADR021): заявка уже лежит в агрегате персонажа.
    /// </summary>
    public static AccessArguments Create(ClaimInfo claim, UserIdentification? user)
    {
        ArgumentNullException.ThrowIfNull(claim);
        return Create(claim.Character, claim.Claim, user);
    }

    private static bool SamePlayerId(UserIdentification? left, UserIdentification? right)
    {
        return left != null && right != null && left.Equals(right);
    }

    // Ответственный мастер управляет своей заявкой, даже если права CanManageClaims у него нет.
    private static bool CanManageClaim(ProjectInfo projectInfo, UserIdentification? user, UserIdentification? responsibleMasterId)
        => SamePlayerId(user, responsibleMasterId) || projectInfo.HasMasterAccess(user, Permission.CanManageClaims);

    /// <summary>
    /// Для добавления заявки нужен особый режим, где у пользователя нет доступа к персонажу (точно), а вот доступ к заявке есть, несмотря на то что заявки нет
    /// </summary>
    public static AccessArguments CreateForAdd(CharacterInfo character, UserIdentification userId)
    {
        ArgumentNullException.ThrowIfNull(character);

        return new AccessArguments(
          character.ProjectInfo.HasMasterAccess(userId),
          PlayerAccessToCharacter: false,
          PlayerAccesToClaim: true,
          EditAllowed: true,
          GamePlotPublishedToAll: false,
          CharacterPublic: character.CharacterTypeInfo.IsNamePublic, IsCapitan: false,
          CanManageClaim: false);
    }

    public static AccessArguments Create(Claim claim, int? userId, ProjectInfo projectInfo)
    {
        ArgumentNullException.ThrowIfNull(claim);

        return new AccessArguments(
            MasterAccess: projectInfo.HasMasterAccess(UserIdentification.FromOptional(userId)),
            PlayerAccessToCharacter: claim.Character.HasPlayerAccess(userId),
            PlayerAccesToClaim: claim.HasPlayerAccesToClaim(userId),
            EditAllowed: projectInfo.IsActive,
            GamePlotPublishedToAll: projectInfo.PublishPlot,
            CharacterPublic: claim.Character.IsPublic, IsCapitan: false,
            CanManageClaim: CanManageClaim(
                projectInfo,
                UserIdentification.FromOptional(userId),
                UserIdentification.FromOptional(claim.ResponsibleMasterUserId)));
    }

    /// <summary>
    /// Права на форме создания персонажа. Самого персонажа ещё нет: ни игрока, ни заявки у него быть не может,
    /// и публичным он пока не считается.
    /// </summary>
    public static AccessArguments CreateForNewCharacter(NewCharacterTarget character, UserIdentification user)
    {
        ArgumentNullException.ThrowIfNull(character);

        return new AccessArguments(
            MasterAccess: character.ProjectInfo.HasMasterAccess(user),
            PlayerAccessToCharacter: false,
            PlayerAccesToClaim: false,
            EditAllowed: character.ProjectInfo.IsActive,
            GamePlotPublishedToAll: character.ProjectInfo.PublishPlot,
            CharacterPublic: false,
            IsCapitan: false,
            CanManageClaim: false);
    }

    public static PlotAccessArguments CreatePlot(ProjectInfo projectInfo, ICurrentUserAccessor currentUserAccessor)
    {
        var permissions = currentUserAccessor.UserIdOrDefault == null ? [] : projectInfo.GetMasterAccess(currentUserAccessor.UserIdentification);
        return new PlotAccessArguments(permissions, projectInfo.PublishPlot, projectInfo.ProjectStatus);
    }

}
