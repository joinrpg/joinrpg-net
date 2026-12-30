namespace JoinRpg.Domain.CharacterFields;

/// <summary>
/// Придумывает значение полю, которое осталось пустым после сохранения.
/// </summary>
public interface IFieldDefaultValueGenerator
{
    /// <returns>Значение для записи в поле; <c>null</c> — оставить поле пустым.</returns>
    string? CreateDefaultValue(ProjectFieldInfo field, FieldDefaultValueContext context);
}
