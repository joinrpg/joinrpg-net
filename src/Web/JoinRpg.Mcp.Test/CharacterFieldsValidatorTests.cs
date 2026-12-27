using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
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
    private const int ListField = 11;
    private const int UsersField = 12;

    private static readonly ProjectIdentification ProjectId = new(1);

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
        Field(ListField, FieldMandatoryStatusApi.Optional, type: "MultiSelect"),
        Field(UsersField, FieldMandatoryStatusApi.Optional, type: "MultiUserLink"),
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

    private static McpFieldValue Value(int fieldId, string value = "x")
        => new() { FieldId = new ProjectFieldIdentification(1, fieldId), Value = value };

    private static McpFieldValue Variants(int fieldId, params ProjectFieldVariantIdentification[] variants)
        => new() { FieldId = new ProjectFieldIdentification(1, fieldId), VariantIds = [.. variants] };

    private static McpFieldValue Users(int fieldId, params UserIdentification[] users)
        => new() { FieldId = new ProjectFieldIdentification(1, fieldId), UserIds = [.. users] };

    private static string Refusal(CharacterTypeApi type, params McpFieldValue[] values)
        => Should.Throw<McpException>(() => CharacterFieldsValidator.Validate(ProjectId, Fields, type, values)).Message;

    private static string UpdateRefusal(params McpFieldValue[] values)
        => Should.Throw<McpException>(() => CharacterFieldsValidator.ValidateUpdate(ProjectId, Fields, hasApprovedClaim: false, values)).Message;

    [Fact]
    public void AllRequiredFilled_ReturnsValues()
    {
        var result = CharacterFieldsValidator.Validate(
            ProjectId, Fields, CharacterTypeApi.Player,
            [Value(NameField, "Гэндальф"), Value(PlayersOnlyField), Value(CheckboxField, "false")]);

        result.Keys.ShouldBe([NameField, PlayersOnlyField, CheckboxField], ignoreOrder: true);
        result[NameField].GetString().ShouldBe("Гэндальф");
    }

    [Fact]
    public void MissingRequired_ListsAllOfThem()
    {
        var message = Refusal(CharacterTypeApi.Player);

        message.ShouldContain("«Поле1»");
        message.ShouldContain("«Поле5»");
        message.ShouldContain("«Поле6»");
        foreach (var notRequired in new[] { "«Поле2»", "«Поле3»", "«Поле4»", "«Поле7»", "«Поле8»", "«Поле9»" })
        {
            message.ShouldNotContain(notRequired);
        }
    }

    [Fact]
    public void BlankRequired_IsMissing()
        => Refusal(CharacterTypeApi.NonPlayer, Value(NameField, " "), Value(CheckboxField, "true"))
            .ShouldContain("не заполнены обязательные поля: поле «Поле1» (ProjectFieldId(1-1))");

    [Theory]
    [InlineData("MultiSelect")]
    [InlineData("UserLink")]
    public void EmptyListInRequired_IsMissing(string type)
    {
        var value = type == "MultiSelect" ? Variants(10) : Users(10);

        Should.Throw<McpException>(() => CharacterFieldsValidator.Validate(
                ProjectId, [Field(10, FieldMandatoryStatusApi.Required, type)], CharacterTypeApi.Player, [value]))
            .Message.ShouldContain("не заполнены обязательные поля: поле «Поле10»");
    }

    [Fact]
    public void SeveralVariantsInDropdown_AreRefused()
        => Should.Throw<McpException>(() => CharacterFieldsValidator.ValidateUpdate(
                ProjectId,
                [Field(10, FieldMandatoryStatusApi.Optional, "Dropdown")],
                hasApprovedClaim: false,
                [Variants(10, new ProjectFieldVariantIdentification(1, 10, 3), new ProjectFieldVariantIdentification(1, 10, 4))]))
            .Message.ShouldContain("только один вариант");

    [Fact]
    public void Npc_DoesNotNeedPlayersOnlyField()
        => CharacterFieldsValidator.Validate(
                ProjectId, Fields, CharacterTypeApi.NonPlayer, [Value(NameField), Value(CheckboxField, "true")])
            .Count.ShouldBe(2);

    [Fact]
    public void UnknownField_IsRefused()
        => Refusal(CharacterTypeApi.NonPlayer, Value(NameField), Value(CheckboxField, "true"), Value(404))
            .ShouldContain("поле ProjectFieldId(1-404): такого поля нет в проекте");

    /// <summary>Можно ли заполнить поле, решает домен: вторая копия этих правил разошлась бы с сайтом.</summary>
    [Theory]
    [InlineData(ClaimField)]
    [InlineData(DeletedField)]
    [InlineData(HeaderField)]
    [InlineData(PlayersOnlyField)]
    public void FieldAvailability_IsLeftToDomain(int fieldId)
    {
        CharacterFieldsValidator.Validate(
                ProjectId, Fields, CharacterTypeApi.NonPlayer, [Value(NameField), Value(CheckboxField, "true"), Value(fieldId)])
            .ShouldContainKey(fieldId);
        CharacterFieldsValidator.ValidateUpdate(ProjectId, Fields, hasApprovedClaim: false, [Value(fieldId)]).ShouldContainKey(fieldId);
    }

    /// <summary>Пустой обязательный пин-код домен отклонил бы, хотя сайт генерирует его сам.</summary>
    [Fact]
    public void BlankValue_IsNotSent()
        => CharacterFieldsValidator.Validate(
                ProjectId, Fields, CharacterTypeApi.NonPlayer,
                [Value(NameField), Value(CheckboxField, "true"), Value(7, ""), Variants(ListField), Users(UsersField)])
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
                () => CharacterFieldsValidator.ValidateSettings(ProjectId, Fields, type, isHot, isAcceptingClaims, slotName, slotLimit))
            .Message.ShouldContain(expected);

    [Fact]
    public void SlotName_IsRefusedOnlyWhenProjectHasNameField()
    {
        CharacterFieldsValidator.ValidateSettings(ProjectId, Fields, CharacterTypeApi.Slot, true, true, "Маг", 0);

        var nameField = Field(NameField, FieldMandatoryStatusApi.Optional);
        nameField.IsNameField = true;
        Should.Throw<McpException>(
                () => CharacterFieldsValidator.ValidateSettings(ProjectId, [nameField], CharacterTypeApi.Slot, false, true, "Маг", null))
            .Message.ShouldContain("поле «Поле1» (ProjectFieldId(1-1))");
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
            ProjectId,
            [.. Fields, Field(10, FieldMandatoryStatusApi.Required)],
            hasApprovedClaim: false, [Value(10, value)]);

        result.ShouldHaveSingleItem().Value.GetString().ShouldBe(value);
    }

    /// <summary>Общий с x-game-api слой ждёт номера через запятую, а пустую строку понимает как очистку.</summary>
    [Fact]
    public void Update_IdsBecomeNumbers_AndEmptyListClears()
    {
        Update(Variants(ListField, new(1, ListField, 3), new(1, ListField, 4))).ShouldBe("3,4");
        Update(Users(UsersField, new(30), new(31))).ShouldBe("30,31");
        Update(Variants(ListField)).ShouldBe("");
        Update(Users(UsersField)).ShouldBe("");

        static string? Update(McpFieldValue value)
            => CharacterFieldsValidator.ValidateUpdate(ProjectId, Fields, hasApprovedClaim: false, [value])
                .ShouldHaveSingleItem().Value.GetString();
    }

    /// <summary>Старый вызов с числом в value не должен ни записаться, ни потеряться молча.</summary>
    [Fact]
    public void ValueInWrongProperty_IsRefused()
    {
        UpdateRefusal(Value(ListField, "3")).ShouldContain("поле «Поле11» (ProjectFieldId(1-11)): значение нужно передать в variantIds");
        UpdateRefusal(Value(UsersField, "30")).ShouldContain("в userIds и только в нём, а передано value");
        UpdateRefusal(Users(NameField, new UserIdentification(30))).ShouldContain("в value и только в нём, а передано userIds");
        UpdateRefusal(new McpFieldValue { FieldId = new(1, NameField) }).ShouldContain("не передано ничего");
        UpdateRefusal(new McpFieldValue { FieldId = new(1, ListField), Value = "", VariantIds = [new(1, ListField, 3)] })
            .ShouldContain("передано value, variantIds");
        Refusal(CharacterTypeApi.NonPlayer, Value(NameField), Value(CheckboxField), Value(ListField, "3")).ShouldContain("variantIds");
    }

    [Fact]
    public void VariantOfOtherField_IsRefused()
        => UpdateRefusal(Variants(ListField, new(1, ListField, 3), new(1, 99, 4)))
            .ShouldContain("варианты другого поля: ProjectFieldVariantId(1-99-4)");

    /// <summary>У пользователя нет проекта, поэтому проверка доступа такой null не увидит.</summary>
    [Fact]
    public void NullUser_IsRefused()
    {
        var authorField = Field(20, FieldMandatoryStatusApi.Required, "ScheduleAuthorField");

        UpdateRefusal(Users(UsersField, [null!])).ShouldContain("null вместо id");
        UpdateRefusal(Users(404, [null!])).ShouldContain("нет в проекте");
        Should.Throw<McpException>(() => CharacterFieldsValidator.Validate(
                ProjectId, [authorField], CharacterTypeApi.Player, [Users(20, new UserIdentification(1), null!)]))
            .Message.ShouldContain("null вместо id");
    }

    [Fact]
    public void Update_NameAndPinCode_CannotBeCleared()
    {
        var name = Field(20, FieldMandatoryStatusApi.Optional);
        name.IsNameField = true;

        var message = Should.Throw<McpException>(() => CharacterFieldsValidator.ValidateUpdate(
            ProjectId, [.. Fields, name], hasApprovedClaim: false, [Value(20, " "), Value(7, "")])).Message;

        message.ShouldContain("поле «Поле20» (ProjectFieldId(1-20)): это поле очистить нельзя");
        message.ShouldContain("поле «Поле7» (ProjectFieldId(1-7)): это поле очистить нельзя");
    }

    /// <summary>На место пустого ведущего сайт ставит игрока принятой заявки.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Update_ScheduleAuthor_CanBeClearedOnlyWithoutApprovedClaim(bool hasApprovedClaim)
    {
        var update = () => CharacterFieldsValidator.ValidateUpdate(
            ProjectId,
            [.. Fields, Field(20, FieldMandatoryStatusApi.Optional, "ScheduleAuthorField")],
            hasApprovedClaim, [Users(20)]);

        if (hasApprovedClaim)
        {
            Should.Throw<McpException>(update).Message.ShouldContain("поле «Поле20» (ProjectFieldId(1-20)): это поле очистить нельзя");
        }
        else
        {
            update().ShouldHaveSingleItem().Value.GetString().ShouldBe("");
        }
    }

    [Fact]
    public void Update_ProblemsAreRefused()
    {
        var message = UpdateRefusal(Value(404), Value(NameField, "а"), Value(NameField, "б"));

        message.ShouldStartWith("Поля персонажа не изменены");
        message.ShouldContain("нет в проекте");
        message.ShouldContain("несколько раз");
    }

    [Fact]
    public void Update_WithoutFields_IsRefused() => UpdateRefusal().ShouldContain("ни одного поля");
}
