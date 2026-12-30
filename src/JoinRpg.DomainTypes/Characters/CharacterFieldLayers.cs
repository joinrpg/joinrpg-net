using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Characters;

public record class CharacterFieldLayers(FieldLayerContainer? ClaimLayer, FieldLayerContainer CharacterLayer, AccessArguments AccessArguments)
{
    /// <summary>
    /// Слои глазами ещё не утверждённой заявки: из персонажа видны только публичные поля.
    /// </summary>
    /// <remarks>
    /// Пока заявка не утверждена, её игрок не имеет доступа к персонажу. Непубличные значения
    /// персонажа не должны ни показываться в такой заявке, ни участвовать в сохранении её полей:
    /// иначе они попадут в слой заявки и при переносе заявки на другого персонажа с последующим
    /// принятием перезапишут его поля.
    ///
    /// Правило живёт здесь одно на всех: <see cref="CharacterInfo"/>.GetFieldLayers слой персонажа
    /// намеренно не фильтрует, потому что поверх него считаются взносы, где фильтрация была бы
    /// неверна. Значит каждый, кто строит слои для неутверждённой заявки, обязан звать это.
    /// </remarks>
    /// <param name="claimLayer"><c>null</c> — заявки ещё нет, игрок только заполняет форму подачи.</param>
    /// <param name="characterLayer">Слой персонажа целиком: непубличное отфильтруется здесь.</param>
    /// <param name="accessArguments">Права того, кто смотрит или сохраняет заявку.</param>
    public static CharacterFieldLayers ForUnapprovedClaim(
        FieldLayerContainer? claimLayer,
        FieldLayerContainer characterLayer,
        AccessArguments accessArguments)
        => new(claimLayer, characterLayer.PublicOnly(), accessArguments);

    public FieldWithValue? GetFieldValue(ProjectFieldIdentification projectFieldId)
    {
        var field = CharacterLayer.ProjectInfo.GetFieldById(projectFieldId);

        return field.BoundTo switch
        {
            FieldBoundTo.Claim => ClaimLayer?.GetFromLayer(projectFieldId, AccessArguments),
            FieldBoundTo.Character => ClaimLayer?.GetFromLayer(projectFieldId, AccessArguments) ?? CharacterLayer.GetFromLayer(projectFieldId, AccessArguments),
            _ => throw new InvalidOperationException(),
        };
    }

    /// <summary>Значения <see cref="GetMergedLayer"/> в порядке полей проекта.</summary>
    public IReadOnlyCollection<FieldWithValue> GetAllFieldsForEdit() => [.. GetMergedLayer().LayerData.Values];

    /// <summary>
    /// Слой с полным набором полей для сохранения: значение каждого поля, разрешённое по слоям
    /// (claim перекрывает character для character-bound), без фильтрации по доступу на просмотр.
    /// В отличие от <see cref="GetSortedFieldsForView"/> в нём есть запись для КАЖДОГО поля (в т.ч. пустая).
    /// </summary>
    /// <remarks>
    /// Объекты слоёв отдаются как есть: <see cref="FieldWithValue"/> неизменяем, и правка
    /// вызывающего (стратегии сохранения, вьюмодели формы заявки) — это новый объект, а не
    /// присваивание в слой.
    /// </remarks>
    public FieldLayerContainer GetMergedLayer()
    {
        var result = new Dictionary<ProjectFieldIdentification, FieldWithValue>();
        foreach (var field in CharacterLayer.ProjectInfo.SortedFields)
        {
            var resolved = field.BoundTo switch
            {
                FieldBoundTo.Claim => ClaimLayer?.LayerData.GetValueOrDefault(field.Id),
                FieldBoundTo.Character =>
                    ClaimLayer?.LayerData.GetValueOrDefault(field.Id)
                    ?? CharacterLayer.LayerData.GetValueOrDefault(field.Id),
                _ => throw new InvalidOperationException(),
            };
            result.Add(field.Id, resolved ?? new FieldWithValue(field, null));
        }
        return new FieldLayerContainer(CharacterLayer.ProjectInfo, result);
    }

    public IEnumerable<FieldWithValue> GetSortedFieldsForView()
    {
        foreach (var field in CharacterLayer.ProjectInfo.SortedFields)
        {
            var value = GetFieldValue(field.Id);
            if (value?.HasViewableValue == true)
            {
                yield return value;
            }
        }
    }
}
