using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class CharacterFieldsValidatorTests
{
    private const int NameField = 1;
    private const int ClaimField = 2;
    private const int DeletedField = 3;
    private const int HeaderField = 4;
    private const int PlayersOnlyField = 5;
    private const int CheckboxField = 6;

    private static readonly ProjectFieldInfo[] Fields =
    [
        Field(NameField, FieldMandatoryStatusApi.Required),
        Field(ClaimField, FieldMandatoryStatusApi.Required, boundTo: FieldBoundToApi.Claim, validForNpc: false),
        Field(DeletedField, FieldMandatoryStatusApi.Required, isActive: false),
        Field(HeaderField, FieldMandatoryStatusApi.Optional, type: "Header"),
        Field(PlayersOnlyField, FieldMandatoryStatusApi.Required, validForNpc: false),
        Field(CheckboxField, FieldMandatoryStatusApi.Required, type: "Checkbox"),
        // Не требуются никогда: пин-код генерирует сайт, а групп у нового персонажа ещё нет.
        Field(7, FieldMandatoryStatusApi.Required, type: "PinCode"),
        Field(8, FieldMandatoryStatusApi.Required, groups: [100]),
        Field(9, FieldMandatoryStatusApi.Recommended),
    ];

    private static ProjectFieldInfo Field(
        int id,
        FieldMandatoryStatusApi mandatory,
        string type = "String",
        FieldBoundToApi boundTo = FieldBoundToApi.Character,
        bool isActive = true,
        bool validForNpc = true,
        int[]? groups = null) => new()
        {
            ProjectFieldId = id,
            FieldName = $"Поле{id}",
            FieldType = type,
            BoundTo = boundTo,
            IsActive = isActive,
            MandatoryStatus = mandatory,
            ValidForNpc = validForNpc,
            ShowForGroupIds = groups ?? [],
        };

    private static McpFieldValue Value(int fieldId, string value = "x") => new() { FieldId = fieldId, Value = value };

    private static string Refusal(CharacterTypeApi type, params McpFieldValue[] values)
        => Should.Throw<McpException>(() => CharacterFieldsValidator.Validate(Fields, type, values)).Message;

    [Fact]
    public void AllRequiredFilled_ReturnsValues()
    {
        var result = CharacterFieldsValidator.Validate(
            Fields, CharacterTypeApi.Player, [Value(NameField, "Гэндальф"), Value(PlayersOnlyField), Value(CheckboxField, "false")]);

        result.Keys.ShouldBe([NameField, PlayersOnlyField, CheckboxField], ignoreOrder: true);
        result[NameField].GetString().ShouldBe("Гэндальф");
    }

    [Fact]
    public void MissingRequired_ListsAllOfThem()
    {
        var message = Refusal(CharacterTypeApi.Player);

        message.ShouldContain("Поле1");
        message.ShouldContain("Поле5");
        message.ShouldContain("Поле6");
        foreach (var notRequired in new[] { "Поле2", "Поле3", "Поле4", "Поле7", "Поле8", "Поле9" })
        {
            message.ShouldNotContain(notRequired);
        }
    }

    [Fact]
    public void BlankRequired_IsMissing()
        => Refusal(CharacterTypeApi.NonPlayer, Value(NameField, " "), Value(CheckboxField, "true"))
            .ShouldContain("не заполнены обязательные поля: поле «Поле1»");

    [Fact]
    public void Npc_DoesNotNeedPlayersOnlyField()
        => CharacterFieldsValidator.Validate(Fields, CharacterTypeApi.NonPlayer, [Value(NameField), Value(CheckboxField, "true")])
            .Count.ShouldBe(2);

    [Fact]
    public void UnknownField_IsRefused()
        => Refusal(CharacterTypeApi.NonPlayer, Value(NameField), Value(CheckboxField, "true"), Value(404))
            .ShouldContain("нет в проекте");

    /// <summary>Можно ли заполнить поле, решает домен: вторая копия этих правил разошлась бы с сайтом.</summary>
    [Theory]
    [InlineData(ClaimField)]
    [InlineData(DeletedField)]
    [InlineData(HeaderField)]
    [InlineData(PlayersOnlyField)]
    public void FieldAvailability_IsLeftToDomain(int fieldId)
    {
        CharacterFieldsValidator.Validate(
                Fields, CharacterTypeApi.NonPlayer, [Value(NameField), Value(CheckboxField, "true"), Value(fieldId)])
            .ShouldContainKey(fieldId);
        CharacterFieldsValidator.ValidateUpdate(Fields, hasApprovedClaim: false, [Value(fieldId)]).ShouldContainKey(fieldId);
    }

    /// <summary>Пустой обязательный пин-код домен отклонил бы, хотя сайт генерирует его сам.</summary>
    [Fact]
    public void BlankValue_IsNotSent()
        => CharacterFieldsValidator.Validate(
                Fields, CharacterTypeApi.NonPlayer, [Value(NameField), Value(CheckboxField, "true"), Value(7, "")])
            .Keys.ShouldBe([NameField, CheckboxField], ignoreOrder: true);

    [Theory]
    [InlineData(CharacterTypeApi.NonPlayer, true, true, null, null, "горячей ролью")]
    [InlineData(CharacterTypeApi.Player, true, false, null, null, "должна принимать заявки")]
    [InlineData(CharacterTypeApi.Player, false, true, "Маг", null, "slotName")]
    [InlineData(CharacterTypeApi.Player, false, true, null, 1, "slotLimit")]
    [InlineData(CharacterTypeApi.Slot, false, true, null, -1, "отрицательным")]
    public void InconsistentSettings_AreRefused(
        CharacterTypeApi type, bool isHot, bool isAcceptingClaims, string? slotName, int? slotLimit, string expected)
        => Should.Throw<McpException>(
                () => CharacterFieldsValidator.ValidateSettings(Fields, type, isHot, isAcceptingClaims, slotName, slotLimit))
            .Message.ShouldContain(expected);

    [Fact]
    public void SlotName_IsRefusedOnlyWhenProjectHasNameField()
    {
        CharacterFieldsValidator.ValidateSettings(Fields, CharacterTypeApi.Slot, true, true, "Маг", 0);

        var nameField = Field(NameField, FieldMandatoryStatusApi.Optional);
        nameField.IsNameField = true;
        Should.Throw<McpException>(
                () => CharacterFieldsValidator.ValidateSettings([nameField], CharacterTypeApi.Slot, false, true, "Маг", null))
            .Message.ShouldContain("поле «Поле1» (1)");
    }

    [Fact]
    public void DuplicateField_IsRefused()
        => Refusal(CharacterTypeApi.NonPlayer, Value(NameField, "а"), Value(NameField, "б"), Value(CheckboxField, "true"))
            .ShouldContain("несколько раз");

    /// <summary>
    /// При правке пропущенные обязательные поля не мешают, а пустое значение — просьба очистить поле, и до домена
    /// оно доходит.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("x")]
    public void Update_NeedsOnlyChangedFields(string value)
    {
        var result = CharacterFieldsValidator.ValidateUpdate(
            [.. Fields, Field(10, FieldMandatoryStatusApi.Required)],
            hasApprovedClaim: false, [Value(10, value)]);

        result.ShouldHaveSingleItem().Value.GetString().ShouldBe(value);
    }

    [Fact]
    public void Update_NameAndPinCode_CannotBeCleared()
    {
        var name = Field(20, FieldMandatoryStatusApi.Optional);
        name.IsNameField = true;

        var message = Should.Throw<McpException>(() => CharacterFieldsValidator.ValidateUpdate(
            [.. Fields, name], hasApprovedClaim: false, [Value(20, " "), Value(7, "")])).Message;

        message.ShouldContain("поле «Поле20» (20): это поле очистить нельзя");
        message.ShouldContain("поле «Поле7» (7): это поле очистить нельзя");
    }

    /// <summary>На место пустого ведущего сайт ставит игрока принятой заявки.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Update_ScheduleAuthor_CanBeClearedOnlyWithoutApprovedClaim(bool hasApprovedClaim)
    {
        var update = () => CharacterFieldsValidator.ValidateUpdate(
            [.. Fields, Field(20, FieldMandatoryStatusApi.Optional, "ScheduleAuthorField")],
            hasApprovedClaim, [Value(20, "")]);

        if (hasApprovedClaim)
        {
            Should.Throw<McpException>(update).Message.ShouldContain("поле «Поле20» (20): это поле очистить нельзя");
        }
        else
        {
            update().ShouldHaveSingleItem().Value.GetString().ShouldBe("");
        }
    }

    [Fact]
    public void Update_ProblemsAreRefused()
    {
        var message = Should.Throw<McpException>(() => CharacterFieldsValidator.ValidateUpdate(
            Fields, hasApprovedClaim: false, [Value(404), Value(NameField, "а"), Value(NameField, "б")])).Message;

        message.ShouldStartWith("Поля персонажа не изменены");
        message.ShouldContain("нет в проекте");
        message.ShouldContain("несколько раз");
    }

    [Fact]
    public void Update_WithoutFields_IsRefused()
        => Should.Throw<McpException>(() => CharacterFieldsValidator.ValidateUpdate(
                Fields, hasApprovedClaim: false, []))
            .Message.ShouldContain("ни одного поля");
}
