using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain.CharacterFields;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using Xunit.Abstractions;

namespace JoinRpg.Domain.Test;

/// <summary>
/// Поле «только для чтения» (<see cref="ProjectFieldEditAccess.ReadOnly"/>, ADR037 §2): обычное сохранение не меняет
/// его никому, а заполнение самим сайтом, принятие заявки, копирование и восстановление работают.
/// </summary>
public class FieldSaveReadOnlyTest(ITestOutputHelper testOutputHelper)
{
    private const int ActiveVariantId = 100;
    private const int DisabledVariantId = 101;
    private const string Generated = "сгенерировано";

    private readonly MockedProject mock = new();

    private sealed class SingleFieldGenerator(ProjectFieldIdentification fieldId) : IFieldDefaultValueGenerator
    {
        public string? CreateDefaultValue(Claim? claim, FieldWithValue field) => Generate(field);

        public string? CreateDefaultValue(Character? character, FieldWithValue field) => Generate(field);

        private string? Generate(FieldWithValue field) => field.Field.Id == fieldId ? Generated : null;
    }

    [Theory]
    // Пустое значение: null, "" и пробелы — одно и то же
    [InlineData(ProjectFieldType.String, null, "")]
    [InlineData(ProjectFieldType.String, null, "  ")]
    [InlineData(ProjectFieldType.String, "было", "было")]
    [InlineData(ProjectFieldType.Text, "было", "было")]
    [InlineData(ProjectFieldType.Text, "первая\nвторая", "первая\r\nвторая")]
    [InlineData(ProjectFieldType.Number, "5", "5")]
    [InlineData(ProjectFieldType.Checkbox, null, "")]
    [InlineData(ProjectFieldType.Checkbox, null, "off")]
    [InlineData(ProjectFieldType.Checkbox, "on", "on")]
    [InlineData(ProjectFieldType.Checkbox, "on", "on,off")]
    [InlineData(ProjectFieldType.Dropdown, "100", "100")]
    // Выключенный вариант: значение старое, его допустимость не проверяется
    [InlineData(ProjectFieldType.Dropdown, "101", "101")]
    [InlineData(ProjectFieldType.MultiSelect, "100,101", "101,100")]
    [InlineData(ProjectFieldType.UserLink, "1", "1")]
    [InlineData(ProjectFieldType.MultiUserLink, "1,2", "2, 1")]
    [InlineData(ProjectFieldType.ScheduleAuthorField, "1,2", "2,1,1")]
    public void Master_SameValue_IsNotChangeAndNotError(ProjectFieldType type, string? stored, string? sent)
    {
        var field = AddField(type: type);
        Store(mock.Character, field, stored);
        var before = mock.Character.JsonData;

        // Пустому чекбоксу само сохранение (не присваивание) ставит "" вместо null — у любого поля, не только у этого
        SaveCharacter(mock.Master, field, sent).Where(f => f.Previous.HasEditableValue || f.New.HasEditableValue).ShouldBeEmpty();

        // Сохранённое представление тоже не трогаем
        FieldLayerContainer.DeserializeFieldLayer(mock.ProjectInfo, before).GetValue(field)
            .ShouldBe(SavedValue(mock.Character, field));
    }

    [Theory]
    [InlineData(ProjectFieldType.String, null, "стало")]
    [InlineData(ProjectFieldType.String, "было", "стало")]
    [InlineData(ProjectFieldType.String, "было", null)]
    [InlineData(ProjectFieldType.Checkbox, null, "on")]
    [InlineData(ProjectFieldType.Checkbox, "on", "")]
    [InlineData(ProjectFieldType.Dropdown, "101", "100")]
    [InlineData(ProjectFieldType.MultiSelect, "100,101", "100")]
    [InlineData(ProjectFieldType.MultiSelect, "100", "100,101")]
    [InlineData(ProjectFieldType.MultiSelect, "100", "")]
    [InlineData(ProjectFieldType.UserLink, "1", "2")]
    [InlineData(ProjectFieldType.MultiUserLink, "1,2", "1")]
    [InlineData(ProjectFieldType.ScheduleAuthorField, "1", "")]
    public void Master_OtherValue_IsRefusedWithFieldName(ProjectFieldType type, string? stored, string? sent)
    {
        var field = AddField(type: type);
        Store(mock.Character, field, stored);
        var before = mock.Character.JsonData;

        var exception = Should.Throw<FieldReadOnlyException>(() => SaveCharacter(mock.Master, field, sent));

        exception.FieldId.ShouldBe(field.Id);
        exception.FieldName.ShouldBe(field.Name);
        mock.Character.JsonData.ShouldBe(before);
    }

    public static TheoryData<FieldBoundTo, bool, bool, string> PlayerAttempts()
    {
        var data = new TheoryData<FieldBoundTo, bool, bool, string>();
        foreach (var boundTo in Enum.GetValues<FieldBoundTo>())
        {
            foreach (var sent in new[] { "секрет", "другое", "" })
            {
                data.Add(boundTo, true, true, sent);
                data.Add(boundTo, true, false, sent);
                data.Add(boundTo, false, true, sent);
                data.Add(boundTo, false, false, sent);
            }
        }
        return data;
    }

    /// <summary>
    /// Ответ игроку не зависит от того, угадал ли он значение, и названия поля не содержит.
    /// </summary>
    [Theory]
    [MemberData(nameof(PlayerAttempts))]
    public void Player_AnyValue_IsRefusedWithoutFieldName(FieldBoundTo boundTo, bool approved, bool visible, string sent)
    {
        var field = AddField(boundTo, canPlayerView: visible);
        var claim = CreateClaim(approved);
        Store(boundTo == FieldBoundTo.Character ? mock.Character : claim, field, "секрет");

        var exception = Should.Throw<NoAccessToProjectException>(() => SaveClaim(mock.Player, claim, field, sent));

        exception.Message.ShouldNotContain(field.Name);
    }

    [Theory]
    [InlineData(FieldBoundTo.Character, false)]
    [InlineData(FieldBoundTo.Character, true)]
    [InlineData(FieldBoundTo.Claim, false)]
    [InlineData(FieldBoundTo.Claim, true)]
    public void Master_SavesClaim_OnlyWithSameValue(FieldBoundTo boundTo, bool approved)
    {
        var field = AddField(boundTo, isPublic: true);
        var claim = CreateClaim(approved);
        Store(boundTo == FieldBoundTo.Character ? mock.Character : claim, field, "было");

        SaveClaim(mock.Master, claim, field, "было").ShouldBeEmpty();
        _ = Should.Throw<FieldReadOnlyException>(() => SaveClaim(mock.Master, claim, field, "стало"));
    }

    /// <summary>Остальные поля того же запроса сохраняются: интеграция может слать все поля сразу.</summary>
    [Fact]
    public void Master_SameValueAmongOthers_SavesOthers()
    {
        var field = AddField();
        var ordinary = AddField(editAccess: ProjectFieldEditAccess.MasterOnly);
        Store(mock.Character, field, "было");

        _ = Helper().SaveCharacterFields(mock.Master.UserId, mock.Character, Layer((field, "было"), (ordinary, "новое")), mock.ProjectInfo);

        SavedValue(mock.Character, field).ShouldBe("было");
        SavedValue(mock.Character, ordinary).ShouldBe("новое");
    }

    [Fact]
    public void EmptyField_GetsGeneratedValue()
    {
        var field = AddField();

        _ = Helper(new SingleFieldGenerator(field.Id))
            .SaveCharacterFields(mock.Master.UserId, mock.Character, FieldLayerContainer.Empty(mock.ProjectInfo), mock.ProjectInfo);

        SavedValue(mock.Character, field).ShouldBe(Generated);
    }

    /// <summary>
    /// Игрок заполнил поле до того, как его закрыли: при принятии из заявки уходит только то, что есть у персонажа.
    /// </summary>
    [Theory]
    [InlineData(ProjectFieldEditAccess.ReadOnly, FieldBoundTo.Character, "персонажа", null)]
    [InlineData(ProjectFieldEditAccess.ReadOnly, FieldBoundTo.Character, null, "игрока")]
    [InlineData(ProjectFieldEditAccess.ReadOnly, FieldBoundTo.Claim, null, "игрока")]
    [InlineData(ProjectFieldEditAccess.Player, FieldBoundTo.Character, "персонажа", "игрока")]
    public void DropReadOnlyFieldsFilledInCharacter_KeepsOthers(
        ProjectFieldEditAccess editAccess, FieldBoundTo boundTo, string? characterValue, string? expectedInClaim)
    {
        var field = AddField(boundTo, editAccess: editAccess);
        Store(mock.Character, field, characterValue);
        var claim = CreateClaim(approved: false);
        Store(claim, field, "игрока");

        claim.DropReadOnlyFieldsFilledInCharacter(mock.ProjectInfo);

        SavedValue(claim, field).ShouldBe(expectedInClaim);
        SavedValue(mock.Character, field).ShouldBe(characterValue);
    }

    /// <summary>Пока заявка не принята, введённое игроком в ней остаётся.</summary>
    [Fact]
    public void UnapprovedClaim_KeepsPlayerValue()
    {
        var field = AddField(isPublic: true);
        Store(mock.Character, field, "персонажа");
        var claim = CreateClaim(approved: false);
        Store(claim, field, "игрока");

        _ = Helper().SaveCharacterFields(mock.Player.UserId, claim, FieldLayerContainer.Empty(mock.ProjectInfo), mock.ProjectInfo);

        SavedValue(claim, field).ShouldBe("игрока");
        SavedValue(mock.Character, field).ShouldBe("персонажа");
    }

    [Theory]
    [InlineData(FieldSaveMode.AllowUnavailable)]
    [InlineData(FieldSaveMode.Restore)]
    public void CopyAndRestore_WriteValue_ButOnlyByMaster(FieldSaveMode mode)
    {
        var field = AddField();
        Store(mock.Character, field, "было");

        _ = Should.Throw<NoAccessToProjectException>(() => SaveCharacter(mock.Player, field, "стало", mode));
        _ = SaveCharacter(mock.Master, field, "стало", mode);

        SavedValue(mock.Character, field).ShouldBe("стало");
    }

    private ProjectFieldInfo AddField(
        FieldBoundTo boundTo = FieldBoundTo.Character,
        ProjectFieldType type = ProjectFieldType.String,
        ProjectFieldEditAccess editAccess = ProjectFieldEditAccess.ReadOnly,
        bool canPlayerView = true,
        bool isPublic = false)
        => mock.AddField(f =>
        {
            f.FieldType = type;
            f.FieldName = $"Поле {editAccess}";
            f.FieldBoundTo = boundTo;
            f.IsPublic = isPublic;
            f.CanPlayerView = canPlayerView;
            f.EditAccess = editAccess;
            f.DropdownValues = [CreateVariant(ActiveVariantId, isActive: true), CreateVariant(DisabledVariantId, isActive: false)];
        });

    private static ProjectFieldDropdownValue CreateVariant(int id, bool isActive) => new()
    {
        ProjectFieldDropdownValueId = id,
        Label = $"Вариант {id}",
        IsActive = isActive,
        Description = new MarkdownDbValue(),
        MasterDescription = new MarkdownDbValue(),
    };

    private Claim CreateClaim(bool approved) => approved
        ? mock.CreateApprovedClaim(mock.Character, mock.Player)
        : mock.CreateClaim(mock.Character, mock.Player);

    private static void Store(IFieldContainter container, ProjectFieldInfo field, string? value)
        => MockedProject.AssignFieldValues(container, new FieldWithValue(field, value));

    private FieldSaveHelper Helper(IFieldDefaultValueGenerator? generator = null)
        => new(generator ?? new MockedFieldDefaultValueGenerator(), new XUnitLogger<FieldSaveHelper>(testOutputHelper));

    private FieldLayerContainer Layer(params (ProjectFieldInfo Field, string? Value)[] values)
        => new(mock.ProjectInfo, values.ToDictionary(v => v.Field.Id.ProjectFieldId, v => v.Value));

    private IReadOnlyCollection<FieldWithPreviousAndNewValue> SaveCharacter(
        User user, ProjectFieldInfo field, string? value, FieldSaveMode mode = FieldSaveMode.Normal)
        => Helper().SaveCharacterFields(user.UserId, mock.Character, Layer((field, value)), mock.ProjectInfo, mode: mode);

    private IReadOnlyCollection<FieldWithPreviousAndNewValue> SaveClaim(User user, Claim claim, ProjectFieldInfo field, string? value)
        => Helper().SaveCharacterFields(user.UserId, claim, Layer((field, value)), mock.ProjectInfo);

    private string? SavedValue(IFieldContainter container, ProjectFieldInfo field)
        => FieldLayerContainer.DeserializeFieldLayer(mock.ProjectInfo, container.JsonData).GetValue(field);
}
