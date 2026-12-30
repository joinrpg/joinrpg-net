using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Test.Characters;

/// <summary>
/// Присваивание значения полю. Ссылки на пользователей — в <see cref="UserLinkFieldTest"/>, а какие варианты можно
/// выбрать — в тестах сохранения полей в <c>JoinRpg.Domain.Test</c>.
/// </summary>
public class FieldWithValueAssignTest
{
    [Theory]
    [InlineData("значение")]
    [InlineData(null)]
    public void HeaderCannotHaveValue(string? value)
    {
        var header = new FieldWithValue(
            ProjectInfoFixture.MakeField(1, ProjectFieldType.Header, name: "Заголовок"), value: null);

        Should.Throw<FieldCannotHaveValueException>(() => header.AssignValue(value, ProjectInfoFixture.AccessArgumentsMaster))
            .FieldName.ShouldBe("Заголовок");
    }

    [Theory]
    [InlineData(ProjectFieldType.String, " ")]
    [InlineData(ProjectFieldType.Dropdown, "")]
    [InlineData(ProjectFieldType.MultiSelect, " , ")]
    public void BlankValueIsStoredAsNull(ProjectFieldType type, string value)
        => new FieldWithValue(ProjectInfoFixture.MakeField(1, type), "1")
            .AssignValue(value, ProjectInfoFixture.AccessArgumentsMaster).Value.ShouldBeNull();

    /// <summary>Снятый чекбокс — пустая строка, а не <c>null</c>: снять обязательный чекбокс не ошибка.</summary>
    [Theory]
    [InlineData("on", "on")]
    [InlineData("off", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void CheckboxIsStoredAsOnOrEmptyString(string? value, string expected)
        => new FieldWithValue(ProjectInfoFixture.MakeField(1, ProjectFieldType.Checkbox), value: null)
            .AssignValue(value, ProjectInfoFixture.AccessArgumentsMaster).Value.ShouldBe(expected);

    [Fact]
    public void AssignReturnsNewValueOfSameField()
    {
        var original = new FieldWithValue(ProjectInfoFixture.MakeField(1), "было");

        var assigned = original.AssignValue("стало", ProjectInfoFixture.AccessArgumentsMaster);

        assigned.Value.ShouldBe("стало");
        assigned.Field.ShouldBeSameAs(original.Field);
        original.Value.ShouldBe("было");
    }

    /// <summary>
    /// Право менять поле проверяет вызывающий: значение по умолчанию при сохранении игроком пишется и в поля, закрытые
    /// для него.
    /// </summary>
    [Fact]
    public void EditAccessIsNotChecked()
    {
        var field = ProjectInfoFixture.MakeField(1, editAccess: ProjectFieldEditAccess.MasterOnly);

        new FieldWithValue(field, value: null)
            .AssignValue("1234", ProjectInfoFixture.AccessArgumentsPlayer).Value.ShouldBe("1234");
    }
}
