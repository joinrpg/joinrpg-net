using JoinRpg.DomainTypes;

namespace JoinRpg.Domain.Test;

public class FieldSettingsRulesTest
{
    private static readonly ProjectFieldIdentification FieldId = new(new ProjectIdentification(1), 1);

    /// <summary>
    /// Допустимые настройки: публичное поле со всем включённым.
    /// </summary>
    /// <remarks>
    /// Тип и значения задаются только конструктором, не через <c>with</c>: от них зависят свойства,
    /// посчитанные в инициализаторах <see cref="ProjectFieldInfo"/>.
    /// </remarks>
    private static ProjectFieldInfo Valid(ProjectFieldType type = ProjectFieldType.Number, params ProjectFieldVariant[] variants)
        => Create(type, variants, isName: false);

    private static ProjectFieldInfo Create(ProjectFieldType type, ProjectFieldVariant[] variants, bool isName)
        => new(
            FieldId,
            "Поле",
            type,
            FieldBoundTo.Character,
            variants,
            Ordering: "",
            Price: type.SupportsPricingOnField() ? 100 : 0,
            ProjectFieldEditAccess.Player,
            type == ProjectFieldType.Header ? MandatoryStatus.Optional : MandatoryStatus.Required,
            ValidForNpc: true,
            IsActive: true,
            GroupsAvailableForIds: [],
            Description: null,
            MasterDescription: null,
            IncludeInPrint: true,
            new ProjectFieldSettings(isName ? FieldId : null, null),
            ProgrammaticValue: null,
            ProjectFieldVisibility.Public,
            SpecialGroupId: null,
            WasEverUsed: false,
            TimeZoneInfo.Utc,
            new CreateUpdateMarksInfo(DateTime.UnixEpoch, null, DateTime.UnixEpoch, null));

    /// <summary>
    /// Скрытое от игрока поле без всего, что требует видимости.
    /// </summary>
    private static ProjectFieldInfo MasterOnly(ProjectFieldType type = ProjectFieldType.Number, params ProjectFieldVariant[] variants)
        => Valid(type, variants) with
        {
            ProjectFieldVisibility = ProjectFieldVisibility.MasterOnly,
            EditAccess = ProjectFieldEditAccess.MasterOnly,
            IncludeInPrint = false,
            Price = 0,
        };

    private static ProjectFieldInfo ReadOnly()
        => Valid() with { EditAccess = ProjectFieldEditAccess.ReadOnly, MandatoryStatus = MandatoryStatus.Optional };

    private static ProjectFieldInfo NameField(ProjectFieldEditAccess editAccess)
        => Create(ProjectFieldType.String, [], isName: true) with { EditAccess = editAccess, MandatoryStatus = MandatoryStatus.Optional };

    private static ProjectFieldVariant Variant(int price, bool isActive = true)
        => new(
            new ProjectFieldVariantIdentification(FieldId, 100),
            "Значение",
            price,
            IsPlayerSelectable: true,
            isActive,
            CharacterGroupId: null,
            Description: null,
            MasterDescription: null,
            ProgrammaticValue: null,
            WasEverUsed: false,
            "Поле");

    public static TheoryData<ProjectFieldInfo> ValidSettings() =>
    [
        Valid(),
        MasterOnly(),
        // Видимое игроку, но не публичное поле
        Valid() with { ProjectFieldVisibility = ProjectFieldVisibility.PlayerAndMaster },
        // Поле заявки без NPC
        Valid() with { BoundTo = FieldBoundTo.Claim, ValidForNpc = false },
        // Необязательный заголовок
        Valid(ProjectFieldType.Header),
        // Цены у значений на скрытом поле без поддержки цен ни на что не влияют
        MasterOnly(ProjectFieldType.ScheduleRoomField, Variant(100)),
        // Видимое поле-список с ценами у значений
        Valid(ProjectFieldType.Dropdown, Variant(100)),
        // Скрытое поле-список с бесплатными значениями
        MasterOnly(ProjectFieldType.Dropdown, Variant(0)),
        // Поле «только для чтения» игроку видеть не обязательно
        ReadOnly(),
        MasterOnly() with { EditAccess = ProjectFieldEditAccess.ReadOnly, MandatoryStatus = MandatoryStatus.Optional },
        NameField(ProjectFieldEditAccess.MasterOnly),
    ];

    [Theory]
    [MemberData(nameof(ValidSettings))]
    public void ValidSettings_NoViolations(ProjectFieldInfo field)
        => FieldSettingsRules.GetViolations(field).ShouldBeEmpty();

    public static TheoryData<ProjectFieldInfo, FieldSettingsViolation> InvalidSettings() => new()
    {
        { MasterOnly() with { EditAccess = ProjectFieldEditAccess.Player }, FieldSettingsViolation.PlayerEditableFieldHiddenFromPlayer },
        { MasterOnly() with { EditAccess = ProjectFieldEditAccess.PlayerAfterApproval }, FieldSettingsViolation.PlayerEditableFieldHiddenFromPlayer },
        { MasterOnly() with { IncludeInPrint = true }, FieldSettingsViolation.PrintedFieldHiddenFromPlayer },
        { MasterOnly() with { Price = 100 }, FieldSettingsViolation.PricedFieldHiddenFromPlayer },
        { MasterOnly(ProjectFieldType.Dropdown, Variant(100)), FieldSettingsViolation.PricedFieldHiddenFromPlayer },
        // Неактивное значение можно снова включить — его цена тоже считается
        { MasterOnly(ProjectFieldType.Dropdown, Variant(100, isActive: false)), FieldSettingsViolation.PricedFieldHiddenFromPlayer },
        { Valid() with { BoundTo = FieldBoundTo.Claim }, FieldSettingsViolation.ClaimFieldValidForNpc },
        { Valid(ProjectFieldType.String) with { Price = 100 }, FieldSettingsViolation.PriceNotSupportedByFieldType },
        // Цену списка задают значениям, а не самому полю; на взнос она не влияет, даже на скрытом поле
        { Valid(ProjectFieldType.Dropdown) with { Price = 100 }, FieldSettingsViolation.PriceNotSupportedByFieldType },
        { MasterOnly(ProjectFieldType.Dropdown) with { Price = 100 }, FieldSettingsViolation.PriceNotSupportedByFieldType },
        { Valid(ProjectFieldType.Header) with { MandatoryStatus = MandatoryStatus.Required }, FieldSettingsViolation.HeaderCannotBeMandatory },
        { Valid(ProjectFieldType.Header) with { MandatoryStatus = MandatoryStatus.Recommended }, FieldSettingsViolation.HeaderCannotBeMandatory },
        { ReadOnly() with { MandatoryStatus = MandatoryStatus.Required }, FieldSettingsViolation.ReadOnlyFieldCannotBeMandatory },
        { ReadOnly() with { MandatoryStatus = MandatoryStatus.Recommended }, FieldSettingsViolation.ReadOnlyFieldCannotBeMandatory },
        { NameField(ProjectFieldEditAccess.ReadOnly), FieldSettingsViolation.NameFieldCannotBeReadOnly },
    };

    [Theory]
    [MemberData(nameof(InvalidSettings))]
    public void InvalidSettings_ReportsViolation(ProjectFieldInfo field, FieldSettingsViolation expected)
        => FieldSettingsRules.GetViolations(field).ShouldBe([expected]);

    [Fact]
    public void SeveralViolations_AllReported()
    {
        var field = MasterOnly() with { EditAccess = ProjectFieldEditAccess.Player, IncludeInPrint = true };

        FieldSettingsRules.GetViolations(field).ShouldBe(
            [FieldSettingsViolation.PlayerEditableFieldHiddenFromPlayer, FieldSettingsViolation.PrintedFieldHiddenFromPlayer],
            ignoreOrder: true);
    }

    [Fact]
    public void EnsureSettingsValid_Violation_Throws()
    {
        var exception = Should.Throw<JoinRpgFieldSettingsViolationException>(
            () => (MasterOnly() with { EditAccess = ProjectFieldEditAccess.Player }).EnsureSettingsValid());

        exception.Violations.ShouldBe([FieldSettingsViolation.PlayerEditableFieldHiddenFromPlayer]);
        exception.ProjectId.ShouldBe(FieldId.ProjectId);
    }

    public static TheoryData<ProjectFieldInfo> MakeValidCases() =>
    [
        MasterOnly() with { EditAccess = ProjectFieldEditAccess.Player },
        MasterOnly() with { IncludeInPrint = true },
        MasterOnly() with { Price = 100 },
        MasterOnly(ProjectFieldType.Dropdown, Variant(100)),
        MasterOnly(ProjectFieldType.Dropdown, Variant(100, isActive: false)),
        Valid() with { BoundTo = FieldBoundTo.Claim },
        Valid(ProjectFieldType.String) with { Price = 100 },
        Valid(ProjectFieldType.Header) with { MandatoryStatus = MandatoryStatus.Required },
        MasterOnly(ProjectFieldType.Dropdown) with { Price = 100, IncludeInPrint = true, BoundTo = FieldBoundTo.Claim },
        NameField(ProjectFieldEditAccess.ReadOnly) with { MandatoryStatus = MandatoryStatus.Required },
    ];

    /// <summary>Копия проекта сохраняет запрет, снимая обязательность, а поле-имя достаётся мастеру.</summary>
    [Fact]
    public void MakeValid_ReadOnly_KeptUnlessNameField()
    {
        var mandatory = FieldSettingsRules.MakeValid(ReadOnly() with { MandatoryStatus = MandatoryStatus.Required });
        mandatory.EditAccess.ShouldBe(ProjectFieldEditAccess.ReadOnly);
        mandatory.MandatoryStatus.ShouldBe(MandatoryStatus.Optional);

        FieldSettingsRules.MakeValid(NameField(ProjectFieldEditAccess.ReadOnly)).EditAccess.ShouldBe(ProjectFieldEditAccess.MasterOnly);
    }

    [Theory]
    [MemberData(nameof(MakeValidCases))]
    public void MakeValid_ResultHasNoViolations(ProjectFieldInfo field)
        => FieldSettingsRules.GetViolations(FieldSettingsRules.MakeValid(field)).ShouldBeEmpty();

    [Fact]
    public void MakeValid_ValidSettings_Unchanged()
    {
        var valid = Valid();
        FieldSettingsRules.MakeValid(valid).ShouldBe(valid);
        var playerAndMaster = Valid() with { ProjectFieldVisibility = ProjectFieldVisibility.PlayerAndMaster };
        FieldSettingsRules.MakeValid(playerAndMaster).ShouldBe(playerAndMaster);
        var masterOnly = MasterOnly();
        FieldSettingsRules.MakeValid(masterOnly).ShouldBe(masterOnly);
    }

    /// <summary>
    /// Что игрок и так видел (редактируемое им, влияющее на взнос), становится ему видно — но не публичным.
    /// </summary>
    [Theory]
    [InlineData(ProjectFieldEditAccess.Player, 0)]
    [InlineData(ProjectFieldEditAccess.PlayerAfterApproval, 0)]
    [InlineData(ProjectFieldEditAccess.MasterOnly, 100)]
    public void MakeValid_SeenByPlayer_BecomesVisible(ProjectFieldEditAccess editAccess, int price)
    {
        var result = FieldSettingsRules.MakeValid(MasterOnly() with { EditAccess = editAccess, Price = price });

        result.ProjectFieldVisibility.ShouldBe(ProjectFieldVisibility.PlayerAndMaster);
        result.EditAccess.ShouldBe(editAccess);
        result.Price.ShouldBe(price);
    }

    [Fact]
    public void MakeValid_HiddenFieldWithPricedVariant_BecomesVisible()
        => FieldSettingsRules.MakeValid(MasterOnly(ProjectFieldType.Dropdown, Variant(100)))
            .ProjectFieldVisibility.ShouldBe(ProjectFieldVisibility.PlayerAndMaster);

    /// <summary>
    /// Явный признак взноса — для переноса, при котором часть значений не переносится.
    /// </summary>
    [Fact]
    public void MakeValid_HasPriceOverride_DecidesVisibility()
    {
        var result = FieldSettingsRules.MakeValid(MasterOnly(ProjectFieldType.Dropdown, Variant(100)), hasPrice: false);

        result.ProjectFieldVisibility.ShouldBe(ProjectFieldVisibility.MasterOnly);
    }

    /// <summary>
    /// Скрытое поле не раскрываем ради распечаток — убираем его из распечаток.
    /// </summary>
    [Fact]
    public void MakeValid_HiddenPrintedField_StaysHiddenAndLeavesPrint()
    {
        var result = FieldSettingsRules.MakeValid(MasterOnly() with { IncludeInPrint = true });

        result.ProjectFieldVisibility.ShouldBe(ProjectFieldVisibility.MasterOnly);
        result.IncludeInPrint.ShouldBeFalse();
    }

    /// <summary>
    /// Цена на поле со значениями на взнос не влияет — её сброс поле не раскрывает.
    /// </summary>
    [Fact]
    public void MakeValid_UnsupportedPrice_ResetWithoutRevealingField()
    {
        var result = FieldSettingsRules.MakeValid(MasterOnly(ProjectFieldType.Dropdown) with { Price = 100 });

        result.Price.ShouldBe(0);
        result.ProjectFieldVisibility.ShouldBe(ProjectFieldVisibility.MasterOnly);
    }

    [Fact]
    public void MakeValid_MandatoryHeader_BecomesOptional()
        => FieldSettingsRules.MakeValid(Valid(ProjectFieldType.Header) with { MandatoryStatus = MandatoryStatus.Required })
            .MandatoryStatus.ShouldBe(MandatoryStatus.Optional);

    [Fact]
    public void MakeValid_ClaimField_NotValidForNpc()
        => FieldSettingsRules.MakeValid(Valid() with { BoundTo = FieldBoundTo.Claim }).ValidForNpc.ShouldBeFalse();
}
