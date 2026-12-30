using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Domain.CharacterFields;

/// <summary>
/// Сохраняет поля персонажа, а если у него есть принятая заявка — и её поля.
/// </summary>
/// <param name="approvedClaim">Принятая заявка; <c>null</c>, если её нет, — тогда поля заявки писать некуда.</param>
internal class SaveToCharacterStrategy(
    Claim? approvedClaim,
    Character character,
    UserIdentification currentUserId,
    IFieldDefaultValueGenerator generator,
    ProjectInfo projectInfo,
    IReadOnlyCollection<CharacterGroupIdentification> regularGroupIds)
    : FieldSaveStrategyBase(
        character.GetId(),
        currentUserId,
        generator,
        new FieldDefaultValueContext(
            character.CharacterName,
            approvedClaim is null ? null : new UserIdentification(approvedClaim.PlayerUserId)),
        projectInfo,
        new CharacterFieldLayers(
            ClaimLayer: FieldLayerContainer.DeserializeFieldLayer(projectInfo, approvedClaim?.JsonData),
            CharacterLayer: FieldLayerContainer.DeserializeFieldLayer(projectInfo, character.JsonData),
            AccessArgumentsFactory.Create(character, currentUserId, projectInfo)))
{
    /// <summary>
    /// Доступность полей считается по группам, которые персонаж получит по итогам операции.
    /// </summary>
    /// <remarks>
    /// Спецгруппы обязаны здесь быть: полю можно ограничить доступность спецгруппой варианта
    /// («поле B видно тем, кто выбрал вариант X поля A»), и без них такое поле внутри сохранения
    /// считалось бы недоступным — не сгенерировалось бы значение по умолчанию, а обязательное поле
    /// можно было бы очистить без ошибки (#4937).
    ///
    /// Спецгруппы берутся по новым значениям полей, поэтому выбрать вариант X и заполнить открытое им
    /// поле можно одним сохранением.
    /// </remarks>
    protected override IFieldAvailabilityTarget GetAvailabilityTarget(FieldLayerContainer assigned)
        => new CharacterItem(
            character,
            [.. ProjectInfo.GroupTree.GetParentGroupIdsIncludingThis(ComputeParentGroupIds(assigned))]);

    /// <summary>
    /// Спецгруппы проставляются по значениям полей, обычные — те, что пришли в сохранение.
    /// </summary>
    private IReadOnlyCollection<CharacterGroupIdentification> ComputeParentGroupIds(FieldLayerContainer working)
        => [.. regularGroupIds.Union(working.GetSpecialGroupsToApply())];

    private string ComputeName(FieldLayerContainer working)
    {
        var name = ProjectInfo.CharacterNameField is null
            ? approvedClaim?.Player.GetDisplayName()
            : working.GetCharacterName();

        if (!string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        // У персонажа из шаблона прежнее имя — это имя шаблона, а у существующего заглушка не меняется от
        // сохранения к сохранению.
        if (!string.IsNullOrWhiteSpace(character.CharacterName))
        {
            return character.CharacterName;
        }

        // Заглушка не строится из CharacterId: сохранение полей идёт до SaveChanges, и у нового персонажа id
        // ещё -1 или 0 — получалось «CHAR-1» (#5673).
        return "CHAR" + Random.Shared.Next(100_000, 1_000_000);
    }

    protected override bool FieldWillBeSaved(FieldWithValue field)
        => approvedClaim is not null || field.Field.BoundTo == FieldBoundTo.Character;

    protected override (CharacterUpdate? Character, FieldLayerContainer? ClaimFields) BuildResult(
        FieldLayerContainer working)
    {
        var characterUpdate = new CharacterUpdate(
            working.BoundTo(FieldBoundTo.Character),
            ComputeName(working),
            working.GetCharacterDescription(),
            ComputeParentGroupIds(working));

        return (characterUpdate, approvedClaim is null ? null : working.BoundTo(FieldBoundTo.Claim));
    }
}
