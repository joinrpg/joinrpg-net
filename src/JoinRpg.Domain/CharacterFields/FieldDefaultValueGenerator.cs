namespace JoinRpg.Domain.CharacterFields;

/// <remarks>
/// Новый генерируемый тип поля добавить и в <c>FieldSetupServiceImpl.HasGeneratedValues</c>: сгенерированные
/// значения не проходят через отметку использованных полей, поэтому такое поле отмечается при создании.
/// </remarks>
internal class FieldDefaultValueGenerator : IFieldDefaultValueGenerator
{
    public string? CreateDefaultValue(ProjectFieldInfo field, FieldDefaultValueContext context)
    {
        if (field.IsScheduleAuthor)
        {
            // Пустой ведущий и так показывается как игрок утверждённой заявки, а записанное
            // значение мастеру видно и его можно поправить
            return context.ApprovedPlayerId?.Value.ToString();
        }

        if (field.BoundTo == FieldBoundTo.Claim)
        {
            // Остальные значения генерируются только полям персонажа
            return null;
        }

        if (field.IsName && context.CharacterName is not null)
        {
            return context.CharacterName;
            // It helps battle akward situations where names was re-bound to some new field
            // and empty values start overwriting names
        }

        if (field.Type == ProjectFieldType.PinCode)
        {
            return Random.Shared.Next(9999).ToString("D4");
        }
        return null;
    }
}
