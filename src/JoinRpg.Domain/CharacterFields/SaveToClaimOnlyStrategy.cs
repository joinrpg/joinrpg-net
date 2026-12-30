using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Domain.CharacterFields;

/// <summary>
/// Сохраняет поля ещё не принятой заявки. Персонаж не меняется.
/// </summary>
internal class SaveToClaimOnlyStrategy(
    Claim claim,
    UserIdentification currentUserId,
    IFieldDefaultValueGenerator generator,
    ProjectInfo projectInfo)
    : FieldSaveStrategyBase(
        new CharacterIdentification(projectInfo.ProjectId, claim.CharacterId),
        currentUserId,
        generator,
        new FieldDefaultValueContext(CharacterName: null, ApprovedPlayerId: null),
        projectInfo,
        CharacterFieldLayers.ForUnapprovedClaim(
            claimLayer: FieldLayerContainer.DeserializeFieldLayer(projectInfo, claim.JsonData),
            characterLayer: FieldLayerContainer.DeserializeFieldLayer(projectInfo, claim.Character.JsonData),
            AccessArgumentsFactory.Create(claim, currentUserId, projectInfo)))
{
    /// <summary>
    /// Персонажа в расчёте доступности нет: заявка не утверждена, поля пишутся только в неё.
    /// Значит поля, ограниченные группами, здесь обязательными не считаются.
    /// </summary>
    protected override IFieldAvailabilityTarget? GetAvailabilityTarget(FieldLayerContainer assigned) => null;

    /// <summary>
    /// Заполнить можно то, что открывают нынешние группы персонажа, — по ним же считает форма заявки.
    /// </summary>
    /// <remarks>
    /// Варианты, выбранные в самой заявке, спецгрупп не дают, пока её не утвердил мастер. Иначе игрок, выбрав
    /// вариант, узнал бы о полях, которые тот открывает, а их существование может быть секретом.
    /// </remarks>
    protected override IFieldAvailabilityTarget GetEditTarget(FieldLayerContainer assigned)
        => new CharacterItem(claim.Character, [.. claim.Character.GetParentGroupIdsToTop(ProjectInfo)]);

    /// <summary>
    /// Персонаж здесь не меняется: игрок правит ещё не утверждённую заявку.
    /// </summary>
    protected override (CharacterUpdate? Character, FieldLayerContainer? ClaimFields) BuildResult(
        FieldLayerContainer working)
    {
        // Character-bound поля, унаследованные от текущего персонажа (не введённые игроком в этой заявке),
        // не должны попадать в Claim.JsonData: иначе при последующем перемещении заявки на другого персонажа
        // и её принятии эти значения перезапишут поля нового персонажа.
        // Поля заявки не наследуются: их надо сохранить, даже если такое же значение оказалось в данных персонажа.
        var inherited = CharacterFieldLayers.CharacterLayer.BoundTo(FieldBoundTo.Character);

        return (null, working.Except(inherited));
    }
}
