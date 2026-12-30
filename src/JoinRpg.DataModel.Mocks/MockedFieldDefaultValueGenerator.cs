using JoinRpg.Domain.CharacterFields;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DataModel.Mocks;

/// <summary>
/// Генератор значений по умолчанию, который ничего не генерирует. Нужен тестам, которые проверяют
/// сохранение полей, а не подстановку умолчаний.
/// </summary>
public class MockedFieldDefaultValueGenerator : IFieldDefaultValueGenerator
{
    public string? CreateDefaultValue(ProjectFieldInfo field, FieldDefaultValueContext context) => null;
}
