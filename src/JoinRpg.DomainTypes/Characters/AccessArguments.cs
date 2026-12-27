namespace JoinRpg.DomainTypes.Characters;
/// <summary>
/// 
/// </summary>
/// <param name="MasterAccess">true if a user is logged in, he is a master of this game, he has access to the character or claim</param>
/// <param name="PlayerAccessToCharacter">true if a user is logged in and he is assigned with the character</param>
/// <param name="PlayerAccesToClaim"> true if a user is logged in and he is the owner of the claim</param>
/// <param name="EditAllowed"></param>
/// <param name="GamePlotPublishedToAll">Весь сюжет игры опубликован для всех (<c>ProjectInfo.PublishPlot</c>); не публикация отдельной вводной</param>
/// <param name="CharacterPublic">Персонаж сам по себе публичный</param>
/// <param name="IsCapitan"></param>
/// <param name="CanManageClaim">
/// Пользователь может управлять заявкой: он её ответственный мастер или мастер с правом <c>CanManageClaims</c>.
/// Без конкретной заявки — всегда false.
/// </param>
public record class AccessArguments(
    bool MasterAccess,
    bool PlayerAccessToCharacter,
    bool PlayerAccesToClaim,
    bool EditAllowed,
    bool GamePlotPublishedToAll,
    bool CharacterPublic,
    bool IsCapitan,
    bool CanManageClaim)
{

    /// <summary>
    /// true if there is master or player access to the character
    /// </summary>
    public bool AnyAccessToCharacter => MasterAccess || PlayerAccessToCharacter;

    public bool CanViewCharacterName => MasterAccess || PlayerAccessToCharacter || CharacterPublic || IsCapitan;

    /// <summary>
    /// true, если страница персонажа доступна текущему пользователю.
    /// Страница персонажа видна, если:
    /// - персонаж публичный (<see cref="CharacterPublic"/>), ИЛИ
    /// - пользователь является мастером проекта (<see cref="MasterAccess"/>), ИЛИ
    /// - пользователь является утверждённым игроком этого персонажа (<see cref="PlayerAccessToCharacter"/>), ИЛИ
    /// - опубликован сюжет всей игры, что открывает всех персонажей читателям (<see cref="GamePlotPublishedToAll"/>).
    /// </summary>
    public bool CanViewCharacterAtAll => CharacterPublic || MasterAccess || PlayerAccessToCharacter || GamePlotPublishedToAll;

    /// <summary>
    /// true, if there is master or player access to the claim
    /// </summary>
    public bool AnyAccessToClaim => PlayerAccesToClaim || MasterAccess;

    public bool CharacterPlotAccess => GamePlotPublishedToAll || PlayerAccessToCharacter || MasterAccess;
    public static AccessArguments None { get; } = new AccessArguments(false, false, false, false, false, false, false, false);
    public bool CanViewDenialStatus => MasterAccess;

    public AccessArguments WithoutMasterAccess() => this with { MasterAccess = false, CanManageClaim = false };

    public override string ToString() => $"AccessArguments(MasterAccess:{MasterAccess}, CharacterAccess:{PlayerAccessToCharacter}, PlayerAccesToClaim:{PlayerAccesToClaim}";
}
